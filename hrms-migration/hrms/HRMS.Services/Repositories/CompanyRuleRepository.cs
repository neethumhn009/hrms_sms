using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using iText.Commons.Actions.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace HRMS.Services.Repositories
{
    public class CompanyRuleRepository : ICompanyRuleInterface
    {
        private readonly ApplicationDbContext _context;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<CompanyRuleRepository> _logger;

        public CompanyRuleRepository(
            ApplicationDbContext context,
            IGenericUserClientRepository userClient,
            ILogger<CompanyRuleRepository> logger)
        {
            _context = context;
            _userClient = userClient;
            _logger = logger;
        }

        private static string BuildSuccessMessage(LeaveValidationResultDto res, CompanyRules rule, int? monthlyAllotment, int carryForwardAvailable, int? totalMonthCap)
        {
            var parts = new List<string>
            {
                $"Requested: {res.RawRequestedDays}",
                $"Deducted: {res.DaysDeducted}"
            };

            if (res.WeekendDaysIncluded > 0 && rule.WeekendsBWLeave == true)
                parts.Add($"Weekends counted: {res.WeekendDaysIncluded}");

            if (res.HolidayDaysIncluded > 0 && rule.HolidaysBWLeave == true)
                parts.Add($"Holidays counted: {res.HolidayDaysIncluded}");

            if (rule.CreditableAccrual && rule.AccrualFrequency == AccrualFrequency.Monthly)
            {
                if (monthlyAllotment.HasValue) parts.Add($"Monthly accrual: {monthlyAllotment.Value}");
                if (rule.CarryForwardEnabled == true) parts.Add($"Carry-forward capacity: {carryForwardAvailable}");
            }

            if (totalMonthCap.HasValue)
                parts.Add($"Monthly cap: {totalMonthCap.Value}");

            return string.Join(" | ", parts);
        }



        public async Task<IEnumerable<CompanyRules>> GetAllAsync(int schoolId)
            => await _context.CompanyRules.ToListAsync();

        public async Task<CompanyRules?> GetByIdAsync(int id)
            => await _context.CompanyRules.FindAsync(id);

        public async Task AddAsync(CompanyRules entity)
        {
            ValidateCompanyRule(entity);

            var leaveNameNormalized = entity.LeaveName?.Trim().ToLowerInvariant() ?? string.Empty;
            var exists = await _context.CompanyRules.AnyAsync(r =>
                r.AdminId == entity.AdminId
                && r.LeaveName != null
                && r.LeaveName.Trim().ToLower() == leaveNameNormalized);

            if (exists)
                throw new ArgumentException("A company rule with the same name already exists for this admin.", nameof(entity.LeaveName));

            await _context.CompanyRules.AddAsync(entity);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(CompanyRules entity)
        {
            ValidateCompanyRule(entity);

            var leaveNameNormalized = entity.LeaveName?.Trim().ToLowerInvariant() ?? string.Empty;
            var exists = await _context.CompanyRules.AnyAsync(r =>
                r.Id != entity.Id
                && r.AdminId == entity.AdminId
                && r.LeaveName != null
                && r.LeaveName.Trim().ToLower() == leaveNameNormalized);

            if (exists)
                throw new ArgumentException("Another company rule with the same name already exists for this admin.", nameof(entity.LeaveName));

            _context.CompanyRules.Update(entity);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id, int schoolId)
        {
            var entity = await _context.CompanyRules.FindAsync(id);
            if (entity == null)
                return;

            // Prevent deletion when the rule is assigned to employees.
            // Only consider assignments that belong to the same school and are assigned to a user.
            var isAssigned = await _context.Set<AssignRule>()
                .AnyAsync(ar => ar.RuleId == id && ar.SchoolId == schoolId && ar.UserId != null);

            if (isAssigned)
            {
                _logger.LogWarning("Prevented deletion of CompanyRule {RuleId} for School {SchoolId} because it is assigned to one or more employees.", id, schoolId);
                throw new InvalidOperationException("Cannot delete this leave rule because it is assigned to one or more employees. Please unassign the rule before deleting.");
            }

            _context.CompanyRules.Remove(entity);
            await _context.SaveChangesAsync();
        }

        /* ========================= RULE ENGINE ========================= */

        public async Task<Result<LeaveValidationResultDto>> ValidateAndComputeLeaveAsync(LeaveValidationRequestDto req, CancellationToken ct = default)
        {
            try
            {
                var rule = await _context.CompanyRules.FirstOrDefaultAsync(r => r.Id == req.RuleId, ct);
                if (rule == null)
                {
                    return new Result<LeaveValidationResultDto>
                    {
                        Success = false,
                        Message = "Rule not found.",
                        StatusCode = "404"
                    };
                }

                if (req.ToDate < req.FromDate)
                {
                    return new Result<LeaveValidationResultDto>
                    {
                        Success = false,
                        Message = "ToDate cannot be before FromDate.",
                        StatusCode = "400"
                    };
                }

                // 1) Fetch user details from SMS (also used for probation gating)
                var userRes = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{req.UserId}");
                if (userRes is null || userRes.Success != true || userRes.Data is null)
                {
                    return new Result<LeaveValidationResultDto>
                    {
                        Success = false,
                        Message = "User not found in SMS.",
                        StatusCode = "404"
                    };
                }

                var user = userRes.Data;

                // 2) Probation / NoticePeriod gating
                bool blockProbation = await IsUnderProbationAsync(rule, user, DateTime.UtcNow, ct);
                if (blockProbation)
                {
                    return new Result<LeaveValidationResultDto>
                    {
                        Success = false,
                        Message = "Leave not allowed during probation as per rule.",
                        StatusCode = "403"
                    };
                }

                bool blockNotice = await IsUnderNoticePeriodAsync(rule, req.UserId, DateTime.UtcNow, ct);
                if (blockNotice)
                {
                    return new Result<LeaveValidationResultDto>
                    {
                        Success = false,
                        Message = "Leave not allowed during notice period as per rule.",
                        StatusCode = "403"
                    };
                }

                // 3) Core date math
                var allDates = EachDayInclusive(req.FromDate.Date, req.ToDate.Date).ToList();
                var res = new LeaveValidationResultDto
                {
                    RawRequestedDays = allDates.Count
                };

                // 4) Weekend / Off-day handling based on WorkWeekRule
                var offDays = await GetOffDaysForSchoolAsync(rule.SchoolId, rule.AdminId, allDates, ct);
                var weekendWithin = allDates.Count(d => offDays.Contains(d));
                var weekendExtra = 0;
                if (rule.WeekendsBWLeave == true)
                {
                    weekendExtra = weekendWithin; // count off-days inside requested range
                }
                else
                {
                    allDates = allDates.Where(d => !offDays.Contains(d)).ToList();
                }

                // 5) Holidays handling from SMS
                int holidayExtra = 0;
                var holidays = await GetHolidaysForSchoolAsync(rule.SchoolId, allDates.Min(), allDates.Max(), ct);
                var holidaySet = holidays.ToHashSet();
                if (rule.HolidaysBWLeave == true)
                {
                    holidayExtra = allDates.Count(d => holidaySet.Contains(d));
                }
                else
                {
                    allDates = allDates.Where(d => !holidaySet.Contains(d)).ToList();
                }

                // Days to deduct after BW weekend/holiday logic
                res.WeekendDaysIncluded = weekendExtra;
                res.HolidayDaysIncluded = holidayExtra;
                res.DaysDeducted = allDates.Count;

                // 6) Continuous cap
                var requestedContinuous = (req.ToDate.Date - req.FromDate.Date).Days + 1;
                if (rule.ContinuousLeavesAllowed is int cla && requestedContinuous > cla)
                {
                    return new Result<LeaveValidationResultDto>
                    {
                        Success = false,
                        Message = $"Requested continuous leave ({requestedContinuous}) exceeds allowed continuous limit ({cla}).",
                        StatusCode = "400"
                    };
                }

                // 7) Accrual + Monthly Cap + Carry-forward
                var (monthlyAllotment, carryForwardAvailable, totalMonthCap) =
                    ComputeAccrualAndMonthlyCaps(rule, req.RuleAssignedOn, req.FromDate);

                var softCap = totalMonthCap;
                var postApproval = req.CurrentMonthApprovedCount + res.DaysDeducted;
                if (softCap.HasValue && postApproval > softCap.Value)
                {
                    return new Result<LeaveValidationResultDto>
                    {
                        Success = false,
                        Message = $"Monthly limit exceeded. Approved: {req.CurrentMonthApprovedCount}, Requested: {res.DaysDeducted}, Limit: {softCap.Value}.",
                        StatusCode = "400"
                    };
                }

                // 8) Encash validations (rule integrity)
                var encashOk = EnsureEncashLimits(rule);
                if (encashOk.Success != true)
                {
                    return new Result<LeaveValidationResultDto>
                    {
                        Success = false,
                        Message = encashOk.Message ?? "Invalid encash configuration.",
                        StatusCode = "400"
                    };
                }

                var successMessage = BuildSuccessMessage(res, rule, monthlyAllotment, carryForwardAvailable, totalMonthCap);
                return new Result<LeaveValidationResultDto>
                {
                    Success = true,
                    Data = res,
                    Message = successMessage,
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ValidateAndComputeLeaveAsync failed for User {User} Rule {Rule}", req.UserId, req.RuleId);
                return new Result<LeaveValidationResultDto>
                {
                    Success = false,
                    Message = "Unexpected error during leave validation.",
                    StatusCode = "500"
                };
            }
        }


    /* ========================= Helpers ========================= */

    private static IEnumerable<DateTime> EachDayInclusive(DateTime from, DateTime to)
        {
            for (var d = from.Date; d <= to.Date; d = d.AddDays(1))
                yield return d;
        }

        private async Task<HashSet<DateTime>> GetOffDaysForSchoolAsync(int schoolId, Guid adminId, List<DateTime> period, CancellationToken ct)
        {
            // Pull the first WorkWeek rule for this school & admin; fallback to school only.
            var ww = await _context.WorkWeeks
                .Where(w => w.SchoolId == schoolId && (w.AdminId == adminId || w.AdminId == null))
                .OrderByDescending(w => w.AdminId != null) // prefer admin-specific
                .FirstOrDefaultAsync(ct);

            var off = new HashSet<DateTime>();
            if (ww == null) return off;

            // Offday “names” per calendar — map textual weekday to dates in the requested period
            var offNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(ww.OffDay)) offNames.Add(ww.OffDay.Trim());

            // Heuristic: also add any DayN properties that equal e.g. "Sunday", "Saturday", etc
            var props = typeof(WorkWeek).GetProperties()
                .Where(p => p.Name.StartsWith("Day", StringComparison.OrdinalIgnoreCase));

            foreach (var p in props)
            {
                if (p.GetValue(ww) is string s && !string.IsNullOrWhiteSpace(s))
                    offNames.Add(s.Trim());
            }

            foreach (var d in period)
            {
                var name = d.ToString("dddd", CultureInfo.InvariantCulture); // Monday, Tuesday ...
                if (offNames.Contains(name))
                    off.Add(d.Date);
            }
            return off;
        }

        private async Task<IEnumerable<DateTime>> GetHolidaysForSchoolAsync(
            int schoolId, DateTime from, DateTime to, CancellationToken ct)
        {
            try
            {
                // Call SMS parent project to fetch holidays and filter by range.
                var url = $"{ApiConstants.GetHolidaysBySchool}?schoolId={schoolId}&from={from:O}&to={to:O}";
                var smsRes = await _userClient.GetAsync<Result<List<HolidayDto>>>(url);
                if (smsRes?.Success == true && smsRes.Data != null)
                    return smsRes.Data.Select(h => h.Date.Date).Distinct();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch holidays from SMS for School {SchoolId}", schoolId);
            }
            return Array.Empty<DateTime>();
        }

        private async Task<bool> IsUnderProbationAsync(CompanyRules rule, UserResponse user, DateTime asOf, CancellationToken ct)
        {
            if (rule.AllowedUnderProbation == true) return false;
            var doj = user.DateOfJoin;
            var ppd = user.ProbationPeriodInDays ?? 0;
            if (doj == null || ppd <= 0) return false;

            return asOf.Date <= doj.Value.Date.AddDays(ppd);
        }

        private async Task<bool> IsUnderNoticePeriodAsync(CompanyRules rule, Guid userId, DateTime asOf, CancellationToken ct)
        {
            if (rule.AllowedUnderNoticePeriod == true) return false;

            var latest = await _context.ResignationForms
                .Where(r => r.UserId == userId && r.ResignationDate != null && r.NoticePeriod != null)
                .OrderByDescending(r => r.ResignationDate)
                .FirstOrDefaultAsync(ct);

            if (latest == null) return false;

            var start = latest.ResignationDate!.Value.Date;
            var days = latest.NoticePeriod!.Value;
            var end = start.AddDays(days);
            return asOf.Date >= start && asOf.Date <= end;
        }

        private (int? monthlyAllotment, int carryForwardAvailable, int? totalMonthCap)
    ComputeAccrualAndMonthlyCaps(CompanyRules rule, DateTime ruleAssignedOn, DateTime forMonth)
        {
            int? monthCap = rule.MaximumLeavesAllowedInMonth; // explicit cap if any
            int? monthlyAllotment = null;
            int carryForward = 0;
            int? annual = null; // FIX: Declare annual outside the if block

            // This is the value configured on the rule (usually annual total)
            if (rule.CreditableAccrual && rule.Days is int annualValue)
            {
                annual = annualValue; // FIX: Assign annual here
                switch (rule.AccrualFrequency)
                {
                    case AccrualFrequency.Monthly:
                        {
                            // Start only from assignment month
                            var startMonth = new DateTime(ruleAssignedOn.Year, ruleAssignedOn.Month, 1);
                            var targetMonth = new DateTime(forMonth.Year, forMonth.Month, 1);

                            if (targetMonth < startMonth)
                            {
                                monthlyAllotment = 0;
                            }
                            else
                            {
                                // simple equal monthly split
                                var perMonth = Math.Max(0, annualValue / 12);
                                monthlyAllotment = perMonth;

                                // Carry forward unused if enabled; (actual unused requires usage history — we supply capacity knob)
                                if (rule.CarryForwardEnabled == true)
                                {
                                    // Upper bound for carry forward into current month:
                                    // Assume any unused from previous months accumulates; cap at annual.
                                    var monthsSinceStart =
                                        ((targetMonth.Year - startMonth.Year) * 12) +
                                        (targetMonth.Month - startMonth.Month);

                                    carryForward = Math.Clamp(monthsSinceStart * perMonth, 0, annualValue);
                                }
                            }

                            break;
                        }

                    case AccrualFrequency.Yearly:
                        {
                            // For YEARLY:
                            //  - Full "annual" (Days) is credited once at assignment (handled elsewhere).
                            //  - We don't treat it as a per-month accrual here.
                            //  - Monthly cap is ONLY from MaximumLeavesAllowedInMonth, if set.
                            //  - If no explicit monthly cap is set, allow full annual allocation per month

                            monthlyAllotment = annualValue;   // Full annual allocation available immediately
                            carryForward = 0;           // yearly credit, carry-forward is handled at year boundary

                            break;
                        }
                }
            }

            // Final month cap priority:
            //  - For Monthly: explicit MaximumLeavesAllowedInMonth else use computed monthlyAllotment
            //  - For Yearly: use MaximumLeavesAllowedInMonth if set, otherwise allow full annual allocation
            int? effectiveCap = monthCap;

            if (rule.AccrualFrequency == AccrualFrequency.Monthly && !monthCap.HasValue)
            {
                effectiveCap = monthlyAllotment;
            }
            else if (rule.AccrualFrequency == AccrualFrequency.Yearly && !monthCap.HasValue && annual.HasValue)
            {
                // For yearly accrual, if no explicit monthly cap is set, allow full annual allocation
                effectiveCap = annual.Value;
            }

            return (monthlyAllotment, carryForward, effectiveCap);
        }


        private Result<bool> EnsureEncashLimits(CompanyRules rule)
        {
            // If encash is disabled, nothing to validate here.
            if (rule.LeaveEncashEnabled != true)
            {
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Encashment disabled; skipping validation.",
                    StatusCode = "200"
                };
            }

            // Encash is enabled; 'Days' must be defined and non-negative.
            if (rule.Days is not int days || days < 0)
            {
                return new Result<bool>
                {
                    Success = false,
                    Message = "When LeaveEncashEnabled is true, 'Days' (annual total) must be set and non-negative.",
                    StatusCode = "400"
                };
            }

            // If ALL balance is encashable, we don't require MaxLeaveEncashable, but still ensure it never implies exceeding 'Days'.
            if (rule.AllLeaveEncashable == true)
            {
                // Nothing more to validate — the upstream balance must still never exceed 'Days'.
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "All balance encashable as per rule.",
                    StatusCode = "200"
                };
            }

            // Otherwise, MaxLeaveEncashable is required and must be within [0, Days].
            if (rule.MaxLeaveEncashable is not int maxEnc)
            {
                return new Result<bool>
                {
                    Success = false,
                    Message = "MaxLeaveEncashable is required when LeaveEncashEnabled is true and AllLeaveEncashable is false.",
                    StatusCode = "400"
                };
            }

            if (maxEnc < 0)
            {
                return new Result<bool>
                {
                    Success = false,
                    Message = "MaxLeaveEncashable cannot be negative.",
                    StatusCode = "400"
                };
            }

            if (maxEnc > days)
            {
                return new Result<bool>
                {
                    Success = false,
                    Message = "MaxLeaveEncashable cannot exceed Days (total annual leaves).",
                    StatusCode = "400"
                };
            }

            return new Result<bool>
            {
                Success = true,
                Data = true,
                Message = "Encash configuration is valid.",
                StatusCode = "200"
            };
        }


        // Defensive validation you already had
        private static void ValidateCompanyRule(CompanyRules entity)
        {

            int radioTrueCount =
                (entity.DutyLeave == true ? 1 : 0) +
                (entity.LossOfPay == true ? 1 : 0) +
                (entity.CompensatoryLeave == true ? 1 : 0);

            if (radioTrueCount > 1)
                throw new ArgumentException("Select only one leave type: Duty Leave, Loss Of Pay, or Compensatory Leave.", nameof(entity));

            if (entity.LossOfPay == true)
            {
                entity.Days = 365;
                entity.WeekendsBWLeave = false;
                entity.HolidaysBWLeave = false;

                entity.CreditableAccrual = true;
                entity.AccrualFrequency = AccrualFrequency.Monthly;
                entity.AccrualPeriod = AccrualPeriod.Start;

                // Optional: null out caps that are irrelevant to LOP
                //entity.MaximumLeavesAllowedInMonth = null;
                //entity.ContinuousLeavesAllowed = null;
            }

            if (entity is null) throw new ArgumentNullException(nameof(entity));

            if (string.IsNullOrWhiteSpace(entity.LeaveName))
                throw new ArgumentException("LeaveName is required and cannot be empty.", nameof(entity.LeaveName));

            const int maxLeaveNameLength = 25;
            if (entity.LeaveName!.Trim().Length > maxLeaveNameLength)
                throw new ArgumentException($"LeaveName cannot exceed {maxLeaveNameLength} characters.", nameof(entity.LeaveName));

            var leaveName = entity.LeaveName.Trim();
            var leaveNamePattern = @"^[\p{L}\s'\-]+$";
            if (!Regex.IsMatch(leaveName, leaveNamePattern, RegexOptions.Compiled))
                throw new ArgumentException("LeaveName contains invalid characters. Only letters, spaces, hyphen and apostrophe are allowed.", nameof(entity.LeaveName));

            if (string.IsNullOrWhiteSpace(entity.Description))
                throw new ArgumentException("Description is required and cannot be empty.", nameof(entity.Description));

            if (entity.Days.HasValue && entity.Days.Value < 0)
                throw new ArgumentException("Days cannot be negative.", nameof(entity.Days));

            if (entity.MaximumLeavesAllowedInMonth.HasValue && entity.MaximumLeavesAllowedInMonth.Value < 0)
                throw new ArgumentException("MaximumLeavesAllowedInMonth cannot be negative.", nameof(entity.MaximumLeavesAllowedInMonth));

            if (entity.ContinuousLeavesAllowed.HasValue && entity.ContinuousLeavesAllowed.Value < 0)
                throw new ArgumentException("ContinuousLeavesAllowed cannot be negative.", nameof(entity.ContinuousLeavesAllowed));
        }
    }
}
