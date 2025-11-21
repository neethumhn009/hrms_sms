using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.LeaveDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Globalization;
using System.Text;

namespace HRMS.Services.Repositories
{
    public class LeaveService : ILeaveService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<LeaveService> _logger;
        private readonly IGenericUserClientRepository _userClient;
        private readonly HttpClient _httpClient;

        public LeaveService(
            ApplicationDbContext db,
            ILogger<LeaveService> logger,
            IGenericUserClientRepository userClient,
            HttpClient httpClient)
        {
            _db = db;
            _logger = logger;
            _userClient = userClient;
            _httpClient = httpClient;
        }

        // Return aggregated rows (one application per group)

        // Add at class scope (LeaveService)
        private async Task AddApprovedLopToPayrollAsync(StaffLeave leave)
        {
            // Guard rails
            if (leave == null) return;
            if (!leave.UserId.HasValue) return;
            if (!leave.LeaveType.HasValue) return;

            // Only if the rule itself is Loss Of Pay
            var rule = await _db.CompanyRules
                .AsNoTracking()
                .FirstOrDefaultAsync(cr => cr.Id == leave.LeaveType.Value);

            if (rule == null || rule.LossOfPay != true)
                return;

            // Add the exact applied units (0.5, 1.0, etc.)
            var units = Convert.ToDecimal(leave.Days ?? 0f);
            if (units <= 0) return;

            // Attribute to the month of the leave (start date preferred; fallbacks are safe)
            var stamp = leave.StrtDate ?? leave.EndDate ?? leave.AdminDecisionDate ?? leave.CreatedDate ?? DateTime.UtcNow;
            var year = stamp.Year;
            var month = stamp.Month;

            // Upsert PayrollAttendance row and ADD the units to LopDays
            var pa = await _db.PayrollAttendances
                .FirstOrDefaultAsync(a => a.UserId == leave.UserId.Value && a.Year == year && a.Month == month);

            if (pa == null)
            {
                pa = new PayrollAttendance
                {
                    UserId = leave.UserId.Value,
                    Year = year,
                    Month = month,
                    AbsentDays = 0,
                    OutstandingAnomalies = 0,
                    LopDays = units,
                    AbsentDates = string.Empty,
                    CreatedAt = DateTime.UtcNow
                };
                _db.PayrollAttendances.Add(pa);
            }
            else
            {
                pa.LopDays += units;
                pa.UpdatedAt = DateTime.UtcNow;
                _db.PayrollAttendances.Update(pa);
            }

            await _db.SaveChangesAsync();
        }


        public async Task<IEnumerable<LeaveResponseDto>> GetAllAsync()
        {
            var entities = await _db.StaffLeave
                .AsNoTracking()
                .Where(l => (l.CancelRequested != true) &&
                            (l.Status == null || !EF.Functions.Like(l.Status, "Cancelled")))
                .OrderByDescending(l => l.AppliedOn)
                .ToListAsync();

            if (entities.Count == 0)
                return Enumerable.Empty<LeaveResponseDto>();

            // Build rule map for leave type names
            var leaveTypeIds = entities
                .Select(e => e.LeaveType)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToList();

            var ruleMap = leaveTypeIds.Count > 0
                ? await _db.CompanyRules
                    .AsNoTracking()
                    .Where(cr => leaveTypeIds.Contains(cr.Id))
                    .ToDictionaryAsync(cr => cr.Id, cr => cr.LeaveName ?? string.Empty)
                : new Dictionary<int, string>();

            // Include employee + approver + admin IDs so we can map names for each
            var userIds = entities
                .Select(e => e.UserId).Where(id => id.HasValue).Select(id => id!.Value)
                .Concat(entities.Select(e => e.ApprovedByManagerId).Where(id => id.HasValue).Select(id => id!.Value))
                .Concat(entities.Select(e => e.AdminId).Where(id => id.HasValue).Select(id => id!.Value))
                // .Concat(entities.Select(e => e.ManagerId).Where(id => id.HasValue).Select(id => id!.Value)) // <= uncomment if you also want ManagerId name
                .Distinct()
                .ToList();

            var userDirectory = await FetchUserDirectoryAsync(userIds);

            return AggregateAndMap(entities, ruleMap, userDirectory);
        }


        // Returns aggregated user logs (grouped by same application)
        public async Task<Result<IEnumerable<LeaveResponseDto>>> GetByUserAsync(Guid userId)
        {
            try
            {
                _logger.LogInformation("Retrieving leave applications for user: {UserId}", userId);

                var entities = await _db.StaffLeave
                    .AsNoTracking()
                    .Where(l => l.UserId == userId
                             && (l.CancelRequested != true)
                             && (l.Status == null || !EF.Functions.Like(l.Status, "Cancelled")))
                    .OrderByDescending(l => l.AppliedOn)
                    .ToListAsync();

                if (entities.Count == 0)
                {
                    return new Result<IEnumerable<LeaveResponseDto>>
                    {
                        Success = true,
                        Data = Enumerable.Empty<LeaveResponseDto>(),
                        Message = "No leave applications found for the user",
                        StatusCode = "200"
                    };
                }

                var leaveTypeIds = entities
                    .Select(e => e.LeaveType)
                    .Where(id => id.HasValue)
                    .Select(id => id!.Value)
                    .Distinct()
                    .ToList();

                var ruleMap = leaveTypeIds.Count > 0
                    ? await _db.CompanyRules
                        .AsNoTracking()
                        .Where(cr => leaveTypeIds.Contains(cr.Id))
                        .ToDictionaryAsync(cr => cr.Id, cr => cr.LeaveName ?? string.Empty)
                    : new Dictionary<int, string>();

                // include employee + approver + admin (optional: manager) so names can be shown
                var userDirectory = await FetchUserDirectoryAsync(
                    entities.Select(e => e.UserId).Where(id => id.HasValue).Select(id => id!.Value)
                        .Concat(entities.Select(e => e.ApprovedByManagerId).Where(id => id.HasValue).Select(id => id!.Value))
                        .Concat(entities.Select(e => e.AdminId).Where(id => id.HasValue).Select(id => id!.Value))
                        // .Concat(entities.Select(e => e.ManagerId).Where(id => id.HasValue).Select(id => id!.Value)) // if you want Manager name too
                        .Distinct()
                );

                var leaveApplications = AggregateAndMap(entities, ruleMap, userDirectory);

                return new Result<IEnumerable<LeaveResponseDto>>
                {
                    Success = true,
                    Data = leaveApplications,
                    Message = $"Successfully retrieved {leaveApplications.Count()} leave applications for user",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving leave applications for user: {UserId}", userId);
                return new Result<IEnumerable<LeaveResponseDto>>
                {
                    Success = false,
                    Data = Enumerable.Empty<LeaveResponseDto>(),
                    Message = $"Error retrieving leave applications: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }
        public async Task<Result<LeaveResponseDto?>> GetByIdAsync(int id)
        {
            try
            {
                var entity = await _db.StaffLeave
                    .AsNoTracking()
                    .FirstOrDefaultAsync(l => l.Id == id);

                if (entity is null)
                {
                    return new Result<LeaveResponseDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Leave application not found",
                        StatusCode = "404"
                    };
                }

                var ruleMap = new Dictionary<int, string>();
                if (entity.LeaveType.HasValue)
                {
                    var cr = await _db.CompanyRules.AsNoTracking()
                        .FirstOrDefaultAsync(c => c.Id == entity.LeaveType.Value);
                    if (cr != null) ruleMap[cr.Id] = cr.LeaveName ?? string.Empty;
                }

                // include employee + approver + admin (optional: manager) for name hydration
                var ids = new List<Guid>();
                if (entity.UserId.HasValue) ids.Add(entity.UserId.Value);
                if (entity.ApprovedByManagerId.HasValue) ids.Add(entity.ApprovedByManagerId.Value);
                if (entity.AdminId.HasValue) ids.Add(entity.AdminId.Value);
                // if (entity.ManagerId.HasValue) ids.Add(entity.ManagerId.Value); // if needed

                var userDirectory = await FetchUserDirectoryAsync(ids);

                var leaveResponse = Map(entity, ruleMap, userDirectory);

                return new Result<LeaveResponseDto?>
                {
                    Success = true,
                    Data = leaveResponse,
                    Message = "Leave application retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving leave application. LeaveId: {LeaveId}", id);
                return new Result<LeaveResponseDto?>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving leave application: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<LeaveResponseDto>> ApplyAsync(Guid userId, LeaveRequestDto dto)
        {
            _logger.LogInformation("Leave apply: user={UserId}, start={Start}, end={End}, s1={S1}, s2={S2}, type={Type}",
                userId, dto.StartDate, dto.EndDate, dto.SelectHalf1, dto.SelectHalf2, dto.LeaveType);

            Guid? reportingManagerId = null;
            try
            {
                var existsRes = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{userId}");
                if (existsRes is null || !existsRes.Success || !existsRes.Data)
                    return Fail("User is not valid. Only SMS users can apply leave.", "404");

                reportingManagerId = await GetReportingManagerIdFromSMSAsync(userId);
                _logger.LogInformation("Reporting manager for user {UserId}: {ManagerId}", userId, reportingManagerId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Leave apply: failed to verify user in SMS");
                return Fail("Failed to verify user in SMS.", "502");
            }

            if (dto.LeaveType is null || dto.LeaveType <= 0) return Fail("LeaveType is required.", "422");
            if (!dto.StartDate.HasValue) return Fail("StartDate is required.", "422");
            if (!dto.SelectHalf1.HasValue || !dto.SelectHalf2.HasValue) return Fail("SelectHalf1 and SelectHalf2 are required.", "422");
            if (string.IsNullOrWhiteSpace(dto.Reason)) return Fail("Leave reason is required.", "422");

            var start = dto.StartDate.Value.Date;
            var end = (dto.EndDate ?? dto.StartDate)!.Value.Date;
            if (end < start) return Fail("EndDate cannot be earlier than StartDate.", "422");

            var nowDate = DateTime.Now.Date;
            var nowTime = DateTime.Now.TimeOfDay;
            if (start < nowDate) return Fail("You cannot apply leave for a past date.", "409");
            if (start == nowDate && nowTime >= new TimeSpan(12, 0, 0))
                return Fail("You cannot apply leave for today after 12:00 PM.", "409");
            if (start > nowDate.AddDays(60))
                return Fail("You cannot apply leave more than 60 days in advance.", "409");

            var s1 = dto.SelectHalf1!.Value;
            var s2 = dto.SelectHalf2!.Value;

            var assignedRules = await _db.Set<AssignRule>()
                .AsNoTracking()
                .Include(a => a.RulesApplied)
                .Where(a => a.UserId == userId)
                .ToListAsync();

            var flatRules = assignedRules
                .Where(a => a.RulesApplied != null)
                .Select(a => a.RulesApplied!)
                .ToList();

            // 🚫 Removed fallback to company rule when user has zero assigned rules
            if (flatRules.Count == 0)
            {
                _logger.LogWarning("ApplyAsync: user {UserId} has 0 assigned RulesApplied entries", userId);
                var companyRulesFallback = await _db.CompanyRules.AsNoTracking().FirstOrDefaultAsync(cr => cr.Id == dto.LeaveType);
                if (companyRulesFallback != null)
                    flatRules.Add(companyRulesFallback);
                else
                    return Fail("You don't have any leave types assigned.", "409");
            }

            int? requestedLeaveType = dto.LeaveType;
            bool hasAssigned = requestedLeaveType.HasValue && flatRules.Any(r => r.Id == requestedLeaveType.Value);

            if (!hasAssigned && requestedLeaveType.HasValue)
            {
                var reqStr = requestedLeaveType.Value.ToString();
                hasAssigned = flatRules.Any(r => string.Equals(r.LeaveName?.Trim(), reqStr, StringComparison.OrdinalIgnoreCase));
            }

            if (!hasAssigned && requestedLeaveType.HasValue)
            {
                var companyRule = await _db.CompanyRules.AsNoTracking().FirstOrDefaultAsync(cr => cr.Id == requestedLeaveType.Value);
                if (companyRule != null && !string.IsNullOrWhiteSpace(companyRule.LeaveName))
                    hasAssigned = flatRules.Any(r => string.Equals(r.LeaveName?.Trim(), companyRule.LeaveName.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            if (!hasAssigned)
            {
                var assignedNames = string.Join(", ", flatRules.Select(r => r.LeaveName ?? r.Id.ToString()));
                return Fail($"You don't have the requested leave type assigned. Assigned: {assignedNames}", "409");
            }

            // Requested calendar/units (respect halves)
            var segments = BuildSegments(start, end, s1, s2);
            var requestedUnits = segments.Sum(s => s.Units);
            int requestedCalendarDays = (end - start).Days + 1;

            if (s1 == StaffLeave.SelectHalf.SecondHalf) requestedUnits -= 0.0;
            if (s2 == StaffLeave.SelectHalf.FirstHalf) requestedUnits -= 0.0;
            if (requestedUnits <= 0) return Fail("Invalid half-day combination for the selected range.", "422");
            if (start == end && s1 == StaffLeave.SelectHalf.SecondHalf && s2 == StaffLeave.SelectHalf.FirstHalf)
                return Fail("Invalid combination for the same day (SecondHalf -> FirstHalf).", "422");

            // Matched rule & available balance
            CompanyRules? matchedFromFlat = flatRules.FirstOrDefault(r => r.Id == dto.LeaveType.Value)
                ?? flatRules.FirstOrDefault(r => string.Equals(r.LeaveName?.Trim(), dto.LeaveType.Value.ToString(), StringComparison.OrdinalIgnoreCase))
                ?? (await _db.CompanyRules.AsNoTracking().FirstOrDefaultAsync(c => c.Id == dto.LeaveType.Value) is { } crMatch
                    ? flatRules.FirstOrDefault(r => string.Equals(r.LeaveName?.Trim(), crMatch.LeaveName?.Trim(), StringComparison.OrdinalIgnoreCase))
                    : null);

            // nominal assigned days (annual)
            double assignedDays = (double)(matchedFromFlat?.Days ?? 0);

            // Compute available credited days up to current month (use summary lookup to account for accruals / joins)
            double creditedAvailableDays;
            try
            {
                creditedAvailableDays = assignedDays; // default fallback

                // For yearly accrual, use full annual allocation immediately
                if (matchedFromFlat?.CreditableAccrual == true && 
                    matchedFromFlat?.AccrualFrequency == AccrualFrequency.Yearly)
                {
                    creditedAvailableDays = assignedDays; // Full annual allocation available immediately
                }
                else
                {
                    // For monthly or other accrual types, use the prorated summary calculation
                    var summary = await GetLeaveSummaryAsync(userId);
                    if (summary?.LeaveTypes != null)
                    {
                        LeaveTypeSummaryDto? sumEntry = null;

                        if (!string.IsNullOrWhiteSpace(matchedFromFlat?.LeaveName))
                        {
                            var nm = matchedFromFlat!.LeaveName!.Trim();
                            sumEntry = summary.LeaveTypes.FirstOrDefault(l => string.Equals(l.LeaveName?.Trim(), nm, StringComparison.OrdinalIgnoreCase));
                        }

                        if (sumEntry == null)
                        {
                            var cr = await _db.CompanyRules.AsNoTracking().FirstOrDefaultAsync(c => c.Id == dto.LeaveType.Value);
                            if (cr != null && !string.IsNullOrWhiteSpace(cr.LeaveName))
                            {
                                sumEntry = summary.LeaveTypes.FirstOrDefault(l => string.Equals(l.LeaveName?.Trim(), cr.LeaveName?.Trim(), StringComparison.OrdinalIgnoreCase));
                            }
                        }

                        if (sumEntry == null)
                        {
                            var idStr = dto.LeaveType.Value.ToString();
                            sumEntry = summary.LeaveTypes.FirstOrDefault(l => string.Equals(l.LeaveName?.Trim(), idStr, StringComparison.OrdinalIgnoreCase));
                        }

                        if (sumEntry != null)
                            creditedAvailableDays = (double)sumEntry.CreditedLeaves;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to compute credited leaves for user {UserId} and leave {LeaveType}", userId, dto.LeaveType);
                creditedAvailableDays = assignedDays;
            }

            // Compute used/reserved (already applied) for this leave type
            var usedOrReserved = await _db.StaffLeave
                .AsNoTracking()
                .Where(l => l.UserId == userId
                            && l.LeaveType == dto.LeaveType
                            && l.Days != null
                            && (l.Status == null
                                || !EF.Functions.Like(l.Status, "Rejected")
                                && !EF.Functions.Like(l.Status, "Cancelled")))
                .SumAsync(l => (double?)l.Days!) ?? 0.0;

            // Use creditedAvailableDays (prorated) instead of nominal annual Days
            var balance = Math.Max(0.0, creditedAvailableDays - usedOrReserved);

            // NEW: Prevent automatic mixing/applying of another leave type.
            // If the requested units exceed the available balance for the selected leave type,
            // notify the user and ask them to apply separately for the remainder.
            if (requestedUnits > balance)
            {
                var leaveName = !string.IsNullOrWhiteSpace(matchedFromFlat?.LeaveName)
                    ? matchedFromFlat!.LeaveName!.Trim()
                    : (dto.LeaveType.HasValue ? dto.LeaveType.Value.ToString() : "selected leave");

                var available = Math.Round(balance, 2);
                var remaining = Math.Round(requestedUnits - balance, 2);

                return Fail($"Insufficient balance for {leaveName}. You have {available:0.##} day(s) available. Please apply the remaining {remaining:0.##} day(s) separately under another leave type", "409");
            }

            // ===== Continuous cap (in days) =====
            int continuousCap = matchedFromFlat?.ContinuousLeavesAllowed ?? int.MaxValue;
            int allowedByContinuousDays = Math.Min(requestedCalendarDays, continuousCap);
            if (allowedByContinuousDays <= 0)
                return Fail($"You can take only {continuousCap} day(s) continuously for {matchedFromFlat?.LeaveName ?? "this leave type"}.", "409");

            // Convert continuous cap (days) to units by walking day-by-day
            double unitsByContinuous = 0.0; int countedDays = 0;
            foreach (var seg in segments)
            {
                if (countedDays >= allowedByContinuousDays) break;
                unitsByContinuous += seg.Units;
                countedDays += 1;
            }

            // ===== Monthly caps per month =====
            Dictionary<string, double>? perMonthRemaining = null;
            {
                int? monthCap = matchedFromFlat?.MaximumLeavesAllowedInMonth;

                if (monthCap == null && matchedFromFlat?.CreditableAccrual == true
                    && matchedFromFlat.AccrualFrequency == AccrualFrequency.Monthly
                    && matchedFromFlat.Days is int annual && annual > 0)
                {
                    monthCap = Math.Max(0, annual / 12);
                }

                if (monthCap.HasValue)
                {
                    perMonthRemaining = await BuildMonthlyAllowanceMapAsync(userId, dto.LeaveType, matchedFromFlat!, segments);
                }
            }

            // ===== Final primary limit =====
            double primaryUnitsGlobalLimit = Math.Min(requestedUnits, Math.Min(balance, unitsByContinuous));

            var createdOn = DateTime.UtcNow;

            // 1) Apply primary (respects per-month remaining if present)
            var primaryApplied = await AddLeavesForSegmentsAsync(
                userId, dto.LeaveType, dto.Reason, reportingManagerId, segments,
                primaryUnitsGlobalLimit, createdOn, perMonthRemaining);

            // NOTE: Do NOT automatically apply remainder to another leave type.
            // If there is a remainder, inform the user and ask them to apply separately.

            if (primaryApplied <= 0.0)
                return Fail("No days could be applied (clashes or no balance).", "409");

            await _db.SaveChangesAsync();

            // ========= Response mapping (primary only) =========
            var first = await _db.StaffLeave.OrderByDescending(s => s.Id).FirstAsync(s => s.UserId == userId);
            var responseRuleMap = new Dictionary<int, string>();
            if (first.LeaveType.HasValue)
            {
                var cr = await _db.CompanyRules.AsNoTracking().FirstOrDefaultAsync(c => c.Id == first.LeaveType.Value);
                if (cr != null) responseRuleMap[cr.Id] = cr.LeaveName ?? string.Empty;
            }

            var responseUserDirectory = await FetchUserDirectoryAsync(new[] { userId });

            var latestCreated = await _db.StaffLeave
                .Where(s => s.UserId == userId && s.AppliedOn == createdOn)
                .ToListAsync();

            var responseList = AggregateAndMap(latestCreated, responseRuleMap, responseUserDirectory);
            var response = responseList.FirstOrDefault() ?? Map(first, responseRuleMap, responseUserDirectory);

            var remainder = Math.Max(0.0, requestedUnits - primaryApplied);
            string msg;
            if (remainder > 0.0)
            {
                msg = $"Applied {primaryApplied:0.##} day(s) to {matchedFromFlat?.LeaveName ?? "selected leave"}. Remaining {remainder:0.##} day(s) were not applied due to insufficient balance. Please apply the remaining days separately under another leave type (for example: Loss Of Pay).";
            }
            else
            {
                msg = $"Leave applied successfully for {primaryApplied:0.##} day(s).";
            }

            return new Result<LeaveResponseDto>
            {
                Success = true,
                Data = response,
                Message = msg,
                StatusCode = "201"
            };

            Result<LeaveResponseDto> Fail(string msg2, string code) =>
                new Result<LeaveResponseDto> { Success = false, Message = msg2, StatusCode = code };
        }
        public async Task<bool> UpdateAsync(int id, Guid userId, LeaveRequestDto dto)
        {
            var entity = await _db.StaffLeave.FindAsync(id);
            if (entity == null || entity.UserId != userId || entity.Status != "Pending")
                return false;

            entity.LeaveType = dto.LeaveType;
            entity.StrtDate = dto.StartDate;
            entity.SelectHalf1 = dto.SelectHalf1;
            entity.EndDate = dto.EndDate;
            entity.SelectHalf2 = dto.SelectHalf2;
            entity.Reason = dto.Reason;

            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RequestCancelAsync(int id, Guid userId)
        {
            var seed = await _db.StaffLeave.FindAsync(id);
            if (seed == null || seed.UserId != userId) return false;

            // Load the whole application (1 row per day/segment)
            var groupRows = await _db.StaffLeave
                .Where(l => l.UserId == userId && l.AppliedOn == seed.AppliedOn)
                .ToListAsync();
            if (groupRows.Count == 0) return false;

            // Disallow if any row is already processed
            if (groupRows.Any(l => string.Equals(l.Status, "Approved", StringComparison.OrdinalIgnoreCase) ||
                                   string.Equals(l.Status, "Rejected", StringComparison.OrdinalIgnoreCase)))
            {
                _logger.LogInformation("Cancel denied: application {AppliedOn} already processed for user {UserId}",
                    seed.AppliedOn, userId);
                return false;
            }

            // Optional safety: don't delete if any date is today or in the past
            var today = DateTime.Today;
            if (groupRows.Any(r =>
            {
                var d = (r.StrtDate ?? r.EndDate)?.Date;
                return d.HasValue && d.Value < today;
            }))
            {
                _logger.LogInformation("Cancel denied: application {AppliedOn} has past date for user {UserId}",
                    seed.AppliedOn, userId);
                return false;
            }

            using var tx = await _db.Database.BeginTransactionAsync();

            // If you have dependents (attachments/notifications), delete them first or enable cascade.
            // Example:
            // var ids = groupRows.Select(x => x.Id).ToList();
            // _db.Attachments.RemoveRange(_db.Attachments.Where(a => ids.Contains(a.StaffLeaveId)));

            _db.StaffLeave.RemoveRange(groupRows);
            await _db.SaveChangesAsync();

            await tx.CommitAsync();

            _logger.LogInformation("Cancelled & deleted {Count} rows for application {AppliedOn} (user {UserId})",
                groupRows.Count, seed.AppliedOn, userId);
            return true;
        }

        public async Task<bool> DecideAsync(int id, Guid approverId, LeaveDecisionDto dto)
        {
            if (dto is null) return false;

            const string Pending = "Pending";
            const string Approved = "Approved";
            const string Rejected = "Rejected";

            // 1) Load the seed entity to get the application details
            var seed = await _db.StaffLeave.FindAsync(id);
            if (seed is null) return false;
            if (seed.CancelRequested == true) return false;
            if (!seed.UserId.HasValue) return false;

            // 2) Load the entire application group (all days for this application)
            var applicationGroup = await _db.StaffLeave
                .Where(l => l.UserId == seed.UserId && 
                           l.AppliedOn == seed.AppliedOn && 
                           l.CancelRequested != true)
                .ToListAsync();

            if (!applicationGroup.Any()) return false;

            // 3) Revert (only from terminal states)
            if (dto.Revert)
            {
                // Check if any row in the group is in terminal state
                var hasTerminalState = applicationGroup.Any(entity =>
                    string.Equals(entity.Status, Approved, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(entity.Status, Rejected, StringComparison.OrdinalIgnoreCase));

                if (!hasTerminalState) return false;

                // Revert all rows in the application group
                foreach (var entity in applicationGroup)
                {
                    entity.Status = Pending;
                    entity.Rejected = false;
                    entity.RejectionReason = null;
                    entity.AdminApprovalStatus = Pending;
                    entity.ManagerApprovalStatus = Pending;
                    entity.AdminId = approverId;
                }

                await _db.SaveChangesAsync();
                return true;
            }

            // 4) Approve/Reject only from Pending - check if any row is not pending
            var hasNonPendingState = applicationGroup.Any(entity =>
                !string.Equals(entity.Status, Pending, StringComparison.OrdinalIgnoreCase));

            if (hasNonPendingState) return false;

            var approvedRows = new List<StaffLeave>();

            // 5) Apply decision to entire application group
            foreach (var entity in applicationGroup)
            {
                if (dto.Approve)
                {
                    // APPROVE (works for single-day or multi-day uniformly)
                    entity.Status = Approved;
                    entity.Rejected = false;
                    entity.RejectionReason = null;
                    entity.AdminApprovalStatus = Approved;
                    entity.ManagerApprovalStatus ??= Approved; // don't overwrite if already set
                    
                    approvedRows.Add(entity);
                }
                else
                {
                    // REJECT (uniform)
                    if (string.IsNullOrWhiteSpace(dto.RejectionReason)) return false;

                    entity.Status = Rejected;
                    entity.Rejected = true;
                    entity.RejectionReason = dto.RejectionReason.Trim();
                    entity.AdminApprovalStatus = Rejected;
                    entity.ManagerApprovalStatus ??= Rejected;
                }

                entity.AdminId = approverId;
                entity.AdminDecisionDate = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync();

            // 6) Handle LOP payroll for approved leaves
            if (dto.Approve)
            {
                foreach (var approvedRow in approvedRows)
                await AddApprovedLopToPayrollAsync(approvedRow);
            }

            _logger.LogInformation("Admin decision applied to {Count} leave row(s) for application AppliedOn={AppliedOn}, UserId={UserId}, Decision={Decision}", 
                applicationGroup.Count, seed.AppliedOn, seed.UserId, dto.Approve ? "Approved" : "Rejected");

            return true;
        }
        public async Task<IEnumerable<LeaveBalanceDto>> GetLeaveBalancesAsync(Guid userId)
        {
            try
            {
                var existsRes = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{userId}");
                if (existsRes is null || !existsRes.Success || !existsRes.Data)
                {
                    _logger.LogWarning("GetLeaveBalancesAsync: user {UserId} not found in SMS", userId);
                    return null;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetLeaveBalancesAsync: failed to verify user in SMS");
                return null;
            }

            var assignedRules = await _db.Set<AssignRule>()
                .AsNoTracking()
                .Include(r => r.RulesApplied)
                .Where(r => r.UserId == userId)
                .ToListAsync();

            // Company rules in DB (master list)
            var companyRules = await _db.CompanyRules.AsNoTracking().ToListAsync();

            // Assigned rules via navigation
            var flatRules = assignedRules
                .Where(r => r.RulesApplied != null)
                .Select(r => r.RulesApplied!)
                .ToList();

            var leaveNames = flatRules
                .Select(r => r.LeaveName)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            // If navigation missing, try mapping assigned RuleId values to CompanyRules
            if (leaveNames.Count == 0)
            {
                var assignedIds = assignedRules
                    .Select(r => (int?)(r.RulesApplied?.Id ?? (r.GetType().GetProperty("RuleId") != null ? (int?)(int)r.GetType().GetProperty("RuleId")!.GetValue(r)! : null)))
                    .Where(id => id.HasValue)
                    .Select(id => id!.Value)
                    .Distinct()
                    .ToList();

                if (assignedIds.Count > 0)
                {
                    leaveNames = companyRules
                        .Where(cr => assignedIds.Contains(cr.Id))
                        .Select(cr => cr.LeaveName)
                        .Where(name => !string.IsNullOrWhiteSpace(name))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
            }

            // 🔒 No fallback: if nothing assigned, return empty list
            if (leaveNames.Count == 0)
            {
                _logger.LogInformation("GetLeaveBalancesAsync: user={UserId} has no assigned leave rules; returning empty.", userId);
                return new List<LeaveBalanceDto>();
            }

            // Applied totals per leave-type id
            var usedLeaves = await _db.StaffLeave
                .AsNoTracking()
                .Where(l => l.UserId == userId
                            && l.Days != null
                            && (l.CancelRequested != true)
                            && (l.Status == null || (!EF.Functions.Like(l.Status, "Rejected") && !EF.Functions.Like(l.Status, "Cancelled"))))
                .GroupBy(l => l.LeaveType)
                .Select(g => new { LeaveTypeId = g.Key, Used = g.Sum(l => l.Days ?? 0f) })
                .ToListAsync();

            var balances = new List<LeaveBalanceDto>();

            foreach (var leaveName in leaveNames)
            {
                float assignedDays = 0f;

                // Get the company rule for this leave name
                var companyRule = companyRules.FirstOrDefault(c =>
                    string.Equals(c.LeaveName?.Trim(), leaveName?.Trim(), StringComparison.OrdinalIgnoreCase));

                // Check if this is a CompensatoryLeave type
                bool isCompensatoryLeave = companyRule?.CompensatoryLeave == true;

                if (isCompensatoryLeave)
                {
                    // For compensatory leaves, get the credited leave count from AssignRule
                    var userAssignRule = assignedRules.FirstOrDefault(ar =>
                        ar.RulesApplied != null &&
                        string.Equals(ar.RulesApplied.LeaveName?.Trim(), leaveName?.Trim(), StringComparison.OrdinalIgnoreCase));

                    if (userAssignRule != null)
                    {
                        assignedDays = (float)userAssignRule.CreditedLeave;
                    }
                }
                else
                {
                    // For regular leaves, use the standard Days from CompanyRules
                    var assignedFromAssign = flatRules.FirstOrDefault(r =>
                        string.Equals(r.LeaveName?.Trim(), leaveName?.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (assignedFromAssign != null)
                    {
                        assignedDays = assignedFromAssign.Days ?? 0;
                    }
                    else
                    {
                        // Use company rule's Days as a secondary mapping (for assigned RuleId path)
                        if (companyRule != null) assignedDays = companyRule.Days ?? 0;
                    }
                }

                // Determine company rule id for this name (if any)
                var crId = companyRule?.Id;

                var used = 0f;
                if (crId.HasValue)
                {
                    used = usedLeaves.FirstOrDefault(u => u.LeaveTypeId == crId)?.Used ?? 0;
                }
                else
                {
                    // If the leaveName happens to be numeric (id as string)
                    if (int.TryParse(leaveName, out var parsedId))
                        used = usedLeaves.FirstOrDefault(u => u.LeaveTypeId == parsedId)?.Used ?? 0;
                }

                balances.Add(new LeaveBalanceDto
                {
                    LeaveType = leaveName ?? string.Empty,
                    Assigned = assignedDays,
                    Used = used
                    // Balance getter computes Assigned - Used
                });
            }

            _logger.LogInformation("GetLeaveBalancesAsync: user={UserId} returns {Count} leave types", userId, balances.Count);
            return balances;
        }
        public async Task<IEnumerable<LeaveBalanceDto>> GetLeaveBalances(Guid userId)
            => await GetLeaveBalancesAsync(userId);

        public async Task<LeaveSummaryDto> GetLeaveSummaryAsync(Guid userId)
        {
            var dto = new LeaveSummaryDto
            {
                UserId = userId,
                LeaveTypes = new List<LeaveTypeSummaryDto>()
            };

            var balances = await GetLeaveBalancesAsync(userId);
            if (balances == null || !balances.Any()) return dto;

            // Master rules and effective-date lookup (reuse pattern from balance-table)
            var companyRules = await _db.CompanyRules.AsNoTracking().ToListAsync();

            var effectiveRaw = await _db.Set<AssignRule>()
                .AsNoTracking()
                .Join(_db.CompanyRules.AsNoTracking(),
                      ar => ar.RuleId,
                      cr => cr.Id,
                      (ar, cr) => new { ar.UserId, ar.RuleId, ar.EffectiveDate, ar.Id, RuleName = cr.LeaveName })
                .Where(x => x.UserId == userId)
                .ToListAsync();

            static DateTime? ParseEff(string? s)
            {
                if (string.IsNullOrWhiteSpace(s)) return null;
                s = s.Trim();

                var gb = System.Globalization.CultureInfo.GetCultureInfo("en-GB");
                var dayFirst = new[]
                {
            "d/M/yyyy","dd/M/yyyy","d/MM/yyyy","dd/MM/yyyy",
            "d-M-yyyy","dd-M-yyyy","d.MM.yyyy","dd.MM.yyyy"
        };
                foreach (var f in dayFirst)
                    if (DateTime.TryParseExact(s, f, gb, System.Globalization.DateTimeStyles.None, out var dt))
                        return dt.Date;

                var monthFirst = new[]
                {
            "M/d/yyyy","MM/d/yyyy","M/dd/yyyy","MM/dd/yyyy",
            "M-d-yyyy","MM-d-yyyy","M.dd.yyyy","MM.dd.yyyy"
        };
                foreach (var f in monthFirst)
                    if (DateTime.TryParseExact(s, f, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dt))
                        return dt.Date;

                if (DateTime.TryParse(s, gb, System.Globalization.DateTimeStyles.None, out var anyGb)) return anyGb.Date;
                if (DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var anyInv)) return anyInv.Date;
                return null;
            }

            static string Norm(string? s)
            {
                s ??= "";
                s = s.Trim().ToLowerInvariant();
                s = s.Replace("leave", "");
                s = new string(s.Where(ch => !char.IsWhiteSpace(ch) && ch != '-' && ch != '_').ToArray());
                return s;
            }

            var effDateByRule = effectiveRaw
                .GroupBy(x => x.RuleId)
                .ToDictionary(
                    g => g.Key,
                    g =>
                    {
                        var latest = g.OrderByDescending(_ => _.Id).Select(_ => _.EffectiveDate).FirstOrDefault();
                        return ParseEff(latest);
                    });

            var effDateByName = effectiveRaw
                .Where(x => !string.IsNullOrWhiteSpace(x.RuleName))
                .GroupBy(x => Norm(x.RuleName))
                .ToDictionary(
                    g => g.Key,
                    g =>
                    {
                        var latest = g.OrderByDescending(_ => _.Id).Select(_ => _.EffectiveDate).FirstOrDefault();
                        return ParseEff(latest);
                    });

            // Date of Join fallback
            DateTime? dateOfJoin = null;
            try
            {
                var ures = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                if (ures?.Success == true && ures.Data != null)
                    dateOfJoin = ures.Data.DateOfJoin?.Date;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "join date fetch failed for {UserId}", userId);
            }
            int joinMonthIndex = dateOfJoin.HasValue ? dateOfJoin.Value.Month - 1 : -1;

            var currentYear = DateTime.Today.Year;
            var currentMonthIndex = DateTime.Today.Month - 1;

            // Build summary entries using effective/start month to prorate credited leaves
            foreach (var b in balances)
            {
                // Annual quota (assigned)
                decimal annualQuota = Math.Max(0m, (decimal)(b.Assigned));
                decimal perMonthCredit = Math.Round(annualQuota / 12m, 2, MidpointRounding.AwayFromZero);

                // Resolve effective date for this leave type (try rule id via companyRules, then by normalized name)
                DateTime? effDt = null;
                var compRule = companyRules.FirstOrDefault(cr =>
                    string.Equals(cr.LeaveName?.Trim(), b.LeaveType?.Trim(), StringComparison.OrdinalIgnoreCase));

                if (compRule != null)
                {
                    if (!effDateByRule.TryGetValue(compRule.Id, out effDt) || !effDt.HasValue)
                    {
                        effDateByName.TryGetValue(Norm(compRule.LeaveName), out effDt);
                    }
                }
                else
                {
                    effDateByName.TryGetValue(Norm(b.LeaveType), out effDt);
                }

                // Calculate credited leaves based on accrual frequency
                decimal creditedLeaves;
                
                // NEW: Check if this is a yearly accrual frequency rule
                if (compRule != null && compRule.CreditableAccrual == true && compRule.AccrualFrequency == AccrualFrequency.Yearly)
                {
                    // For yearly accrual, show full annual quota as credited leaves
                    creditedLeaves = annualQuota;
                }
                else
                {
                    // For monthly or other accrual types, use the prorated calculation
                    // Determine start month index for credits this year
                    int startIndex = 0; // default Jan
                    if (effDt.HasValue)
                    {
                        if (effDt.Value.Year < currentYear) startIndex = 0;
                        else if (effDt.Value.Year > currentYear) startIndex = 12; // no credits this year
                        else startIndex = effDt.Value.Month - 1;
                    }
                    else if (joinMonthIndex >= 0)
                    {
                        startIndex = joinMonthIndex;
                    }

                    // Months credited so far (from startIndex up to currentMonthIndex inclusive)
                    int monthsCredited = 0;
                    if (startIndex <= currentMonthIndex)
                        monthsCredited = currentMonthIndex - startIndex + 1;
                    else
                        monthsCredited = 0;

                    creditedLeaves = Math.Round(perMonthCredit * monthsCredited, 2, MidpointRounding.AwayFromZero);
                }

                var appliedLeaves = (decimal)(b.Used);

                dto.LeaveTypes.Add(new LeaveTypeSummaryDto
                {
                    LeaveName = b.LeaveType ?? string.Empty,
                    CreditedLeaves = creditedLeaves,
                    TotalLeaves = annualQuota,
                    AppliedLeaves = appliedLeaves,
                    PenaltyDeduction = 0m,
                    LeaveBalance = Math.Round(creditedLeaves - appliedLeaves, 2, MidpointRounding.AwayFromZero),
                    EffectiveDate = effDt
                });
            }

            return dto;
        }
        // Change: credited leaves now start no earlier than the employee's joining month (if available),
        //        otherwise fallback to existing academic start month behaviour.

        public async Task<LeaveBalanceTableDto> GetLeaveBalanceTableCustomAsync(Guid userId)
        {
            var months = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
            var result = new LeaveBalanceTableDto { Months = months.ToList(), Leaves = new List<MonthlyLeaveDto>() };

            // ---------- Balances & master rules ----------
            var balances = (await GetLeaveBalancesAsync(userId))?.ToList() ?? new List<LeaveBalanceDto>();

            // 🚫 If no assigned balances, return empty table (no fallback to all rules)
            if (!balances.Any()) return result;

            var companyRules = await _db.CompanyRules.AsNoTracking().ToListAsync();

            // ---------- EffectiveDate lookup ----------
            var effectiveRaw = await _db.Set<AssignRule>()
                .AsNoTracking()
                .Join(_db.CompanyRules.AsNoTracking(),
                      ar => ar.RuleId,
                      cr => cr.Id,
                      (ar, cr) => new { ar.UserId, ar.RuleId, ar.EffectiveDate, ar.Id, RuleName = cr.LeaveName })
                .Where(x => x.UserId == userId)
                .ToListAsync();

            static DateTime? ParseEff(string? s)
            {
                if (string.IsNullOrWhiteSpace(s)) return null;
                s = s.Trim();

                var gb = System.Globalization.CultureInfo.GetCultureInfo("en-GB");
                var dayFirst = new[]
                {
                    "d/M/yyyy","dd/M/yyyy","d/MM/yyyy","dd/MM/yyyy",
                    "d-M-yyyy","dd-M-yyyy","d.MM.yyyy","dd.MM.yyyy"
                };
                foreach (var f in dayFirst)
                    if (DateTime.TryParseExact(s, f, gb, System.Globalization.DateTimeStyles.None, out var dt))
                        return dt.Date;

                var monthFirst = new[]
                {
                    "M/d/yyyy","MM/d/yyyy","M/dd/yyyy","MM/dd/yyyy",
                    "M-d-yyyy","MM-d-yyyy","M.dd.yyyy","MM.dd.yyyy"
                };
                foreach (var f in monthFirst)
                    if (DateTime.TryParseExact(s, f, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dt))
                        return dt.Date;

                if (DateTime.TryParse(s, gb, System.Globalization.DateTimeStyles.None, out var anyGb)) return anyGb.Date;
                if (DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var anyInv)) return anyInv.Date;
                return null;
            }

            static string Norm(string? s)
            {
                s ??= "";
                s = s.Trim().ToLowerInvariant();
                s = s.Replace("leave", "");
                s = new string(s.Where(ch => !char.IsWhiteSpace(ch) && ch != '-' && ch != '_').ToArray());
                return s;
            }

            var effDateByRule = effectiveRaw
                .GroupBy(x => x.RuleId)
                .ToDictionary(
                    g => g.Key,
                    g =>
                    {
                        var latest = g.OrderByDescending(_ => _.Id).Select(_ => _.EffectiveDate).FirstOrDefault();
                        return ParseEff(latest);
                    });

            var effDateByName = effectiveRaw
                .Where(x => !string.IsNullOrWhiteSpace(x.RuleName))
                .GroupBy(x => Norm(x.RuleName))
                .ToDictionary(
                    g => g.Key,
                    g =>
                    {
                        var latest = g.OrderByDescending(_ => _.Id).Select(_ => _.EffectiveDate).FirstOrDefault();
                        return ParseEff(latest);
                    });

            // ---------- Date of Join fallback (only if no EffectiveDate) ----------
            DateTime? dateOfJoin = null;
            try
            {
                var ures = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                if (ures?.Success == true && ures.Data != null)
                    dateOfJoin = ures.Data.DateOfJoin?.Date;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "join date fetch failed for {UserId}", userId);
            }
            int joinMonthIndex = dateOfJoin.HasValue ? dateOfJoin.Value.Month - 1 : -1;

            // current month index (ensure we only credit up to current month)
            int currentMonthIndex = DateTime.Today.Month - 1;
            var currentYear = DateTime.Today.Year;

            // ---------- Applied totals per month per leave-type ----------
            var staffLeaves = await _db.StaffLeave.AsNoTracking()
                .Where(l => l.UserId == userId
                            && l.Days != null
                            && (l.CancelRequested != true)
                            && (l.Status == null
                                || (!EF.Functions.Like(l.Status, "Rejected")
                                    && !EF.Functions.Like(l.Status, "Cancelled"))))
                .ToListAsync();

            var monthlyAppliedByType = new Dictionary<int, decimal[]>();
            foreach (var row in staffLeaves)
            {
                if (!row.LeaveType.HasValue || !row.StrtDate.HasValue) continue;
                var id = row.LeaveType.Value;
                var m = row.StrtDate.Value.Month - 1;
                if (!monthlyAppliedByType.TryGetValue(id, out var arr))
                {
                    arr = new decimal[12];
                    monthlyAppliedByType[id] = arr;
                }
                arr[m] += Convert.ToDecimal(row.Days ?? 0f);
            }

            // ---------- Penalties aggregated per leave name per month ----------
            var penaltyLogs = await _db.Set<PenaltyLog>().AsNoTracking()
                .Where(p => p.UserId == userId)
                .ToListAsync();

            var penaltyByLeaveName = new Dictionary<string, decimal[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var pl in penaltyLogs)
            {
                var leaveName = (pl.LeaveType ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(leaveName)) continue;

                int monthIndex = -1;
                if (!string.IsNullOrWhiteSpace(pl.Month))
                {
                    var mtrim = pl.Month.Trim();
                    if (int.TryParse(mtrim, out var mi) && mi >= 1 && mi <= 12)
                        monthIndex = mi - 1;
                    else
                    {
                        for (int i = 0; i < months.Length; i++)
                        {
                            if (mtrim.IndexOf(months[i], StringComparison.OrdinalIgnoreCase) >= 0
                                || months[i].IndexOf(mtrim, StringComparison.OrdinalIgnoreCase) >= 0)
                            { monthIndex = i; break; }
                        }
                    }
                }
                if (monthIndex < 0) continue;

                if (!decimal.TryParse(pl.Deduction?.Trim() ?? "0",
                                      System.Globalization.NumberStyles.Any,
                                      System.Globalization.CultureInfo.InvariantCulture,
                                      out var ded))
                    ded = 0m;

                var key = leaveName.ToLowerInvariant();
                if (!penaltyByLeaveName.TryGetValue(key, out var arr))
                {
                    arr = new decimal[12];
                    penaltyByLeaveName[key] = arr;
                }
                arr[monthIndex] += ded;
            }

            // ---------- Map balances for quick quota lookup ----------
            var balanceMap = balances
                .Where(b => !string.IsNullOrWhiteSpace(b.LeaveType))
                .ToDictionary(b => b.LeaveType!.Trim().ToLowerInvariant(), b => b, StringComparer.OrdinalIgnoreCase);

            // ---------- Drive table strictly from assigned rules ----------
            IEnumerable<(int Id, string Name, float Days)> leaveSources;

            var assignedNames = new HashSet<string>(
                balances.Select(b => b.LeaveType?.Trim() ?? string.Empty),
                StringComparer.OrdinalIgnoreCase);

            if (companyRules.Any())
            {
                leaveSources = companyRules
                    .Where(cr => !string.IsNullOrWhiteSpace(cr.LeaveName) && assignedNames.Contains(cr.LeaveName!.Trim()))
                    .Select(cr => (cr.Id, cr.LeaveName ?? cr.Id.ToString(), cr.Days ?? 0f));
            }
            else
            {
                // fallback if no company rules exist at all: mirror assigned balances
                leaveSources = balances.Select((b, idx) => (idx + 1, b.LeaveType ?? $"Leave-{idx + 1}", b.Assigned));
            }

            // ---------- Build rows ----------
            foreach (var src in leaveSources)
            {
                // Applied per month
                var applied = companyRules.Any()
                    ? (monthlyAppliedByType.TryGetValue(src.Id, out var arr) ? arr.ToList() : Enumerable.Repeat(0m, 12).ToList())
                    : (int.TryParse(src.Name, out var parsedId) && monthlyAppliedByType.TryGetValue(parsedId, out var arr2)
                        ? arr2.ToList()
                        : Enumerable.Repeat(0m, 12).ToList());

                // Annual quota & per-month credit
                balanceMap.TryGetValue(src.Name.Trim().ToLowerInvariant(), out var balDto);
                decimal annualQuota = (decimal)(balDto?.Assigned ?? src.Days);
                if (annualQuota < 0) annualQuota = 0;
                decimal perMonthCredit = Math.Round(annualQuota / 12m, 2, MidpointRounding.AwayFromZero);

                // Credited array
                var credited = Enumerable.Repeat(0m, 12).ToArray();

                // Start month: EffectiveDate month (same year), else DoJ month, else January.
                int startIndex = 0; // Jan default
                DateTime? effDt = null;

                if (!effDateByRule.TryGetValue(src.Id, out effDt) || !effDt.HasValue)
                {
                    effDateByName.TryGetValue(Norm(src.Name), out effDt);
                }

                if (effDt.HasValue)
                {
                    if (effDt.Value.Year < currentYear) startIndex = 0;
                    else if (effDt.Value.Year > currentYear) startIndex = 12; // no credits this year
                    else startIndex = effDt.Value.Month - 1;
                }
                else if (joinMonthIndex >= 0)
                {
                    startIndex = joinMonthIndex;
                }

                // --- Special-case: Yearly accrual rules get the full annual quota in the start month ---
                var compRule = companyRules.FirstOrDefault(cr => cr.Id == src.Id);
                if (compRule != null && compRule.CreditableAccrual == true && compRule.AccrualFrequency == AccrualFrequency.Yearly)
                {
                    // Only credit if the start month is in or before current month and is a valid month index
                    if (startIndex >= 0 && startIndex <= currentMonthIndex && startIndex < 12)
                    {
                        credited[startIndex] += annualQuota;
                    }
                }
                else
                {
                    // Only credit up to currentMonthIndex (do not pre-credit future months)
                    int from = Math.Min(startIndex, 12);
                    int to = Math.Min(currentMonthIndex, 11);
                    for (int m = from; m <= to; m++)
                    {
                        if (m >= 0 && m < 12)
                            credited[m] += perMonthCredit;
                    }
                }

                // Penalties
                var key = src.Name.Trim().ToLowerInvariant();
                penaltyByLeaveName.TryGetValue(key, out var penaltyArr);
                var penaltyList = penaltyArr != null
                    ? penaltyArr.Select(d => (decimal?)Math.Round(d, 2, MidpointRounding.AwayFromZero)).ToList()
                    : Enumerable.Repeat<decimal?>(0m, 12).ToList();

                var closing = new List<decimal>(12);
                decimal running = 0m;
                for (int m = 0; m < 12; m++)
                {
                    running += credited[m];
                    running -= applied[m];
                    var pen = penaltyArr != null ? penaltyArr[m] : 0m;
                    running -= pen;
                    if (running < 0) running = 0;
                    closing.Add(Math.Round(running, 2, MidpointRounding.AwayFromZero));
                }

                // --- NEW: clear future-month values so UI doesn't show closing for months beyond current ---
                for (int m = currentMonthIndex + 1; m < 12; m++)
                {
                    credited[m] = 0m;
                    applied[m] = 0m;
                    if (penaltyArr != null) penaltyArr[m] = 0m;
                    if (penaltyList != null && penaltyList.Count == 12) penaltyList[m] = 0m;
                    closing[m] = 0m;
                }

                result.Leaves.Add(new MonthlyLeaveDto
                {
                    LeaveType = src.Id,
                    Name = src.Name,
                    CreditedLeaves = credited.Select(c => Math.Round(c, 2, MidpointRounding.AwayFromZero)).ToList(),
                    AppliedLeave = applied.Select(a => Math.Round(a, 2, MidpointRounding.AwayFromZero)).ToList(),
                    PenaltyDeduction = penaltyList,
                    ClosingBalance = closing
                });
            }

            return result;
        }

        public async Task<Result<bool>> ManagerApproveLeaveAsync(int leaveId, Guid managerId, string? comment = null)
        {
            try
            {
                var seed = await _db.StaffLeave.FindAsync(leaveId);
                if (seed == null) return new() { Success = false, Message = "Leave application not found.", StatusCode = "404", Data = false };
                if (seed.CancelRequested) return new() { Success = false, Message = "Cannot approve a leave that has cancellation requested.", StatusCode = "400", Data = false };
                if (!seed.UserId.HasValue) return new() { Success = false, Message = "Leave has no employee associated.", StatusCode = "409", Data = false };

                // authorize (same logic you had)
                bool authorized =
                    (seed.ManagerId.HasValue && seed.ManagerId.Value == managerId) ||
                    await IsManagerMappedAsync(managerId, seed.UserId.Value) ||
                    await VerifyManagerAuthorityAsync(managerId, seed.UserId.Value);
                if (!authorized) return new() { Success = false, Message = "You are not authorized to approve this leave application.", StatusCode = "403", Data = false };

                // Inline group fetch (no helper)
                var group = await _db.StaffLeave
                    .Where(l => l.UserId == seed.UserId && l.AppliedOn == seed.AppliedOn && l.CancelRequested != true)
                    .ToListAsync();

                var now = DateTime.UtcNow;
                var approvedNow = new List<StaffLeave>();

                using var tx = await _db.Database.BeginTransactionAsync();

                foreach (var row in group)
                {
                    // skip already terminal rows
                    if (string.Equals(row.Status, "Approved", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(row.Status, "Rejected", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!row.ManagerId.HasValue) row.ManagerId = managerId; // keep owning manager if missing
                    row.ApprovedByManagerId = managerId;                    // who actually approved

                    row.ManagerApprovalStatus = "Approved";
                    row.ManagerComment = comment;
                    row.ManagerDecisionDate = now;

                    row.Status = "Approved";
                    row.Rejected = false;
                    row.RejectionReason = null;

                    approvedNow.Add(row);
                }

                if (approvedNow.Count == 0)
                    return new() { Success = true, Message = "Leave is already approved.", StatusCode = "200", Data = true };

                await _db.SaveChangesAsync();
                await tx.CommitAsync();

                // LOP → payroll for any rows that became approved
                foreach (var row in approvedNow)
                    await AddApprovedLopToPayrollAsync(row);

                return new() { Success = true, Message = $"Leave application approved ({approvedNow.Count} day(s)).", StatusCode = "200", Data = true };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error approving leave {LeaveId} by manager {ManagerId}", leaveId, managerId);
                return new() { Success = false, Message = "An error occurred while approving the leave application.", StatusCode = "500", Data = false };
            }
        }


        public async Task<Result<bool>> ManagerRejectLeaveAsync(int leaveId, Guid managerId, string rejectionReason)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(rejectionReason))
                    return new() { Success = false, Message = "Rejection reason is required.", StatusCode = "400", Data = false };

                var seed = await _db.StaffLeave.FindAsync(leaveId);
                if (seed == null) return new() { Success = false, Message = "Leave application not found.", StatusCode = "404", Data = false };
                if (seed.CancelRequested) return new() { Success = false, Message = "Cannot reject a leave that has cancellation requested.", StatusCode = "400", Data = false };
                if (!seed.UserId.HasValue) return new() { Success = false, Message = "Leave has no employee associated.", StatusCode = "409", Data = false };

                bool authorized =
                    (seed.ManagerId.HasValue && seed.ManagerId.Value == managerId) ||
                    await IsManagerMappedAsync(managerId, seed.UserId.Value) ||
                    await VerifyManagerAuthorityAsync(managerId, seed.UserId.Value);
                if (!authorized) return new() { Success = false, Message = "You are not authorized to reject this leave application.", StatusCode = "403", Data = false };

                var group = await _db.StaffLeave
                    .Where(l => l.UserId == seed.UserId && l.AppliedOn == seed.AppliedOn && l.CancelRequested != true)
                    .ToListAsync();

                // ❗ NEW: Block reject if any day in this application is today or in the past
                var today = DateTime.Today;
                bool hasPastOrToday = group.Any(r =>
                {
                    var d = (r.StrtDate ?? r.EndDate)?.Date;
                    return d.HasValue && d.Value <= today;
                });
                if (hasPastOrToday)
                {
                    _logger.LogInformation("ManagerReject blocked: leave contains today/past date. AppliedOn={AppliedOn}, UserId={UserId}, ManagerId={ManagerId}",
                        seed.AppliedOn, seed.UserId, managerId);

                    return new()
                    {
                        Success = false,
                        StatusCode = "409",
                        Data = false,
                        Message = "The leave date is today or has passed, so it cannot be rejected."
                        // or your exact phrasing: "The date leave applied is passed, so cannot reject."
                    };
                }

                var now = DateTime.UtcNow;
                int rejected = 0;

                using var tx = await _db.Database.BeginTransactionAsync();

                foreach (var row in group)
                {
                    if (string.Equals(row.Status, "Approved", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(row.Status, "Rejected", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!row.ManagerId.HasValue) row.ManagerId = managerId;
                    row.ApprovedByManagerId = managerId; // who rejected (audit)

                    row.ManagerApprovalStatus = "Rejected";
                    row.ManagerComment = rejectionReason;
                    row.ManagerRejectionReason = rejectionReason;
                    row.ManagerDecisionDate = now;

                    row.Status = "Rejected";
                    row.Rejected = true;
                    row.RejectionReason = $"Manager: {rejectionReason}";
                    rejected++;
                }

                if (rejected == 0)
                    return new() { Success = true, Message = "Leave is already processed.", StatusCode = "200", Data = true };

                await _db.SaveChangesAsync();
                await tx.CommitAsync();

                return new() { Success = true, Message = $"Leave application rejected by manager ({rejected} day(s)).", StatusCode = "200", Data = true };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error rejecting leave {LeaveId} by manager {ManagerId}", leaveId, managerId);
                return new() { Success = false, Message = "An error occurred while rejecting the leave application.", StatusCode = "500", Data = false };
            }
        }




        public async Task<Result<bool>> AdminApproveLeaveAsync(int leaveId, Guid adminId, string? comment = null)
        {
            try
            {
                var leave = await _db.StaffLeave.FindAsync(leaveId);
                if (leave == null) return new Result<bool> { Success = false, Message = "Leave application not found.", StatusCode = "404", Data = false };

                if (leave.AdminApprovalStatus == "Approved")
                    return new Result<bool> { Success = false, Message = "Leave has already been approved by admin.", StatusCode = "400", Data = false };
                if (leave.AdminApprovalStatus == "Rejected")
                    return new Result<bool> { Success = false, Message = "Leave has been rejected by admin.", StatusCode = "400", Data = false };
                if (leave.CancelRequested)
                    return new Result<bool> { Success = false, Message = "Cannot approve a leave that has cancellation requested.", StatusCode = "400", Data = false };


                bool willBecomeApprovedNow =
                    !string.Equals(leave.Status, "Approved", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(leave.ManagerApprovalStatus, "Approved", StringComparison.OrdinalIgnoreCase);

                leave.AdminApprovalStatus = "Approved";
                leave.AdminId = adminId;
                leave.AdminComment = comment;
                leave.AdminDecisionDate = DateTime.UtcNow;

                if (!leave.ApprovedByManagerId.HasValue && leave.UserId.HasValue)
                {
                    bool adminIsManager =
                        (leave.ManagerId.HasValue && leave.ManagerId.Value == adminId)
                        || await IsManagerMappedAsync(adminId, leave.UserId.Value)
                        || await VerifyManagerAuthorityAsync(adminId, leave.UserId.Value);

                    if (adminIsManager)
                    {
                        leave.ApprovedByManagerId = adminId; // <-- key line
                    }
                }

                if (leave.ManagerApprovalStatus == "Approved")
                {
                    leave.Status = "Approved";
                    leave.Rejected = false;
                    leave.RejectionReason = null;
                }

                if (willBecomeApprovedNow)
                {
                    leave.Status = "Approved";
                    leave.Rejected = false;
                    leave.RejectionReason = null;
                }

                await _db.SaveChangesAsync();

                if (willBecomeApprovedNow)
                {
                    await AddApprovedLopToPayrollAsync(leave);
                }

                _logger.LogInformation("Leave {LeaveId} approved by admin {AdminId}", leaveId, adminId);

                return new Result<bool>
                {
                    Success = true,
                    Message = leave.Status == "Approved"
                        ? "Leave approved successfully. Both manager and admin approvals completed."
                        : "Admin approval completed. Waiting for manager approval.",
                    StatusCode = "200",
                    Data = true
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error approving leave {LeaveId} by admin {AdminId}", leaveId, adminId);
                return new Result<bool>
                {
                    Success = false,
                    Message = "An error occurred while approving the leave application.",
                    StatusCode = "500",
                    Data = false
                };
            }
        }

        public async Task<Result<bool>> AdminRejectLeaveAsync(int leaveId, Guid adminId, string rejectionReason)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(rejectionReason))
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Message = "Rejection reason is required.",
                        StatusCode = "400",
                        Data = false
                    };
                }

                var leave = await _db.StaffLeave.FindAsync(leaveId);
                if (leave == null)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Message = "Leave application not found.",
                        StatusCode = "404",
                        Data = false
                    };
                }

                if (leave.AdminApprovalStatus != "Pending" && leave.AdminApprovalStatus != null)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Message = "Leave has already been processed by admin.",
                        StatusCode = "400",
                        Data = false
                    };
                }

                leave.AdminApprovalStatus = "Rejected";
                leave.AdminId = adminId;
                leave.AdminComment = rejectionReason;
                leave.AdminRejectionReason = rejectionReason;
                leave.AdminDecisionDate = DateTime.UtcNow;
                leave.Status = "Rejected";
                leave.Rejected = true;
                leave.RejectionReason = $"Admin: {rejectionReason}";

                await _db.SaveChangesAsync();

                _logger.LogInformation("Leave {LeaveId} rejected by admin {AdminId}", leaveId, adminId);

                return new Result<bool>
                {
                    Success = true,
                    Message = "Leave application rejected by admin.",
                    StatusCode = "200",
                    Data = true
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error rejecting leave {LeaveId} by admin {AdminId}", leaveId, adminId);
                return new Result<bool>
                {
                    Success = false,
                    Message = "An error occurred while rejecting the leave application.",
                    StatusCode = "500",
                    Data = false
                };
            }
        }

        public async Task<IEnumerable<LeaveResponseDto>> GetPendingLeavesForAdminAsync()
        {
            try
            {
                var pendingLeaves = await _db.StaffLeave
                    .AsNoTracking()
                    .Where(l => (l.AdminApprovalStatus == "Pending" || l.AdminApprovalStatus == null) &&
                               !l.CancelRequested)
                    .OrderByDescending(l => l.AppliedOn)
                    .ToListAsync();

                if (!pendingLeaves.Any())
                {
                    return Enumerable.Empty<LeaveResponseDto>();
                }

                var leaveTypeIds = pendingLeaves
                    .Select(l => l.LeaveType)
                    .Where(id => id.HasValue)
                    .Select(id => id!.Value)
                    .Distinct()
                    .ToList();

                var ruleMap = leaveTypeIds.Count > 0
                    ? await _db.CompanyRules
                        .AsNoTracking()
                        .Where(cr => leaveTypeIds.Contains(cr.Id))
                        .ToDictionaryAsync(cr => cr.Id, cr => cr.LeaveName ?? string.Empty)
                    : new Dictionary<int, string>();

                var userIds = pendingLeaves
                    .Select(l => l.UserId)
                    .Where(id => id.HasValue)
                    .Select(id => id!.Value)
                    .Distinct()
                    .ToList();

                var userDirectory = await FetchUserDirectoryAsync(userIds);

                return AggregateAndMap(pendingLeaves, ruleMap, userDirectory);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting pending leaves for admin");
                return Enumerable.Empty<LeaveResponseDto>();
            }
        }

        public async Task<IEnumerable<LeaveResponseDto>> GetManagerApprovedLeavesAsync()
        {
            try
            {
                var managerApprovedLeaves = await _db.StaffLeave
                    .AsNoTracking()
                    .Where(l => l.ManagerApprovalStatus == "Approved" &&
                               (l.AdminApprovalStatus == "Pending" || l.AdminApprovalStatus == null) &&
                               !l.CancelRequested)
                    .OrderByDescending(l => l.ManagerDecisionDate)
                    .ToListAsync();

                if (!managerApprovedLeaves.Any())
                {
                    return Enumerable.Empty<LeaveResponseDto>();
                }

                var leaveTypeIds = managerApprovedLeaves
                    .Select(l => l.LeaveType)
                    .Where(id => id.HasValue)
                    .Select(id => id!.Value)
                    .Distinct()
                    .ToList();

                var ruleMap = leaveTypeIds.Count > 0
                    ? await _db.CompanyRules
                        .AsNoTracking()
                        .Where(cr => leaveTypeIds.Contains(cr.Id))
                        .ToDictionaryAsync(cr => cr.Id, cr => cr.LeaveName ?? string.Empty)
                    : new Dictionary<int, string>();

                var userIds = managerApprovedLeaves
                    .Select(l => l.UserId)
                    .Where(id => id.HasValue)
                    .Select(id => id!.Value)
                    .Distinct()
                    .ToList();

                var userDirectory = await FetchUserDirectoryAsync(userIds);

                return AggregateAndMap(managerApprovedLeaves, ruleMap, userDirectory);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting manager approved leaves");
                return Enumerable.Empty<LeaveResponseDto>();
            }
        }

        // Helpers

        private async Task<bool> VerifyManagerAuthorityAsync(Guid managerId, Guid employeeId)
        {
            try
            {
                // Fast path: mapping table (primary + secondary)
                if (await IsManagerMappedAsync(managerId, employeeId))
                    return true;

                // Fallback to your existing SMS name-based logic
                var managerResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{managerId}");
                if (managerResult?.Success != true || managerResult.Data == null) return false;

                var employeeResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{employeeId}");
                if (employeeResult?.Success != true || employeeResult.Data == null) return false;

                var managerName = $"{managerResult.Data.FirstName} {managerResult.Data.LastName}".Trim();
                var employeeManagerName = employeeResult.Data.ManagerName?.Trim();

                return string.Equals(managerName, employeeManagerName, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying manager authority for manager {ManagerId} and employee {EmployeeId}", managerId, employeeId);
                return false;
            }
        }


        private async Task<Guid?> GetReportingManagerIdFromSMSAsync(Guid employeeId)
        {
            try
            {
                _logger.LogInformation("Fetching employee from SMS: {EmployeeId}", employeeId);

                var empRes = await _userClient.GetAsync<Result<UserResponse>>(
                    $"{ApiConstants.GetUserDetails}/{employeeId}");

                if (empRes?.Success != true || empRes.Data == null)
                {
                    _logger.LogWarning("Employee not found in SMS: {EmployeeId}", employeeId);
                    return null;
                }

                var emp = empRes.Data;

                if (string.IsNullOrWhiteSpace(emp.ManagerName))
                {
                    _logger.LogWarning("No ManagerName for employee {EmployeeId}", employeeId);
                    return null;
                }

                var schoolId = emp.SchoolId.GetValueOrDefault(1);
                var allRes = await _userClient.GetAsync<Result<List<UserResponse>>>(
                    $"{ApiConstants.GetAllUsers}/{schoolId}");

                if (allRes?.Success != true || allRes.Data == null || allRes.Data.Count == 0)
                {
                    _logger.LogWarning("GetAllUsers returned no users for SchoolId={SchoolId}", schoolId);
                    return null;
                }

                var users = allRes.Data;
                var want = Normalize(emp.ManagerName);

                var full = users.FirstOrDefault(u =>
                    !string.IsNullOrWhiteSpace(u.FirstName) &&
                    !string.IsNullOrWhiteSpace(u.LastName) &&
                    Normalize($"{u.FirstName} {u.LastName}") == want)?.Id;
                if (full.HasValue && full.Value != Guid.Empty) return full.Value;

                var rev = users.FirstOrDefault(u =>
                    !string.IsNullOrWhiteSpace(u.FirstName) &&
                    !string.IsNullOrWhiteSpace(u.LastName) &&
                    Normalize($"{u.LastName} {u.FirstName}") == want)?.Id;
                if (rev.HasValue && rev.Value != Guid.Empty) return rev.Value;

                var mid = users.FirstOrDefault(u =>
                    !string.IsNullOrWhiteSpace(u.FirstName) &&
                    !string.IsNullOrWhiteSpace(u.LastName) &&
                    Normalize($"{u.FirstName} {u.MiddleName} {u.LastName}") == want)?.Id;
                if (mid.HasValue && mid.Value != Guid.Empty) return mid.Value;

                var byEmpId = users.FirstOrDefault(u =>
                    !string.IsNullOrWhiteSpace(u.employeeId) &&
                    Normalize(u.employeeId) == want)?.Id;
                if (byEmpId.HasValue && byEmpId.Value != Guid.Empty) return byEmpId.Value;

                var wantTokens = want.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
                var partial = users.FirstOrDefault(u =>
                {
                    var nm = Normalize($"{u.FirstName} {u.MiddleName} {u.LastName}");
                    var tokens = nm.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    return tokens.Any(t => wantTokens.Contains(t));
                })?.Id;

                if (partial.HasValue && partial.Value != Guid.Empty) return partial.Value;

                _logger.LogWarning("Manager not found by name for employee {EmployeeId} (ManagerName: {ManagerName})",
                    employeeId, emp.ManagerName);
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resolving manager for employee {EmployeeId}", employeeId);
                return null;
            }

            static string Normalize(string s) =>
                string.Join(' ', s.Trim()
                                  .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                                  .Select(x => x.ToLowerInvariant()));
        }

        private LeaveResponseDto Map(
    StaffLeave l,
    Dictionary<int, string> ruleMap,
    Dictionary<Guid, UserDirectoryEntry> userDirectory)
        {
            var dto = new LeaveResponseDto
            {
                Id = l.Id,
                LeaveType = l.LeaveType,
                StartDate = l.StrtDate,
                SelectHalf1 = l.SelectHalf1,
                EndDate = l.EndDate,
                SelectHalf2 = l.SelectHalf2,
                Reason = l.Reason,
                AppliedOn = l.AppliedOn,
                Status = l.Status,
                CancelRequested = l.CancelRequested,
                UserId = l.UserId,
                Username = l.Username,
                Days = l.Days,

                // unified approver id in the DTO: prefer manager approver, else admin
                ApprovedByManagerId = l.ApprovedByManagerId ?? l.AdminId
            };

            // employee name/id
            if (l.UserId.HasValue && userDirectory.TryGetValue(l.UserId.Value, out var udir))
            {
                dto.EmployeeName = !string.IsNullOrWhiteSpace(udir.DisplayName) ? udir.DisplayName
                                 : (string.IsNullOrWhiteSpace(l.Username) ? null : l.Username);
                dto.EmpId = string.IsNullOrWhiteSpace(udir.EmpId) ? null : udir.EmpId;
            }
            else
            {
                dto.EmployeeName = string.IsNullOrWhiteSpace(l.Username) ? null : l.Username;
                dto.EmpId = null;
            }

            // leave type name
            if (l.LeaveType.HasValue && ruleMap.TryGetValue(l.LeaveType.Value, out var ltName) && !string.IsNullOrWhiteSpace(ltName))
                dto.LeaveTypeName = ltName;
            else if (l.LeaveType.HasValue)
                dto.LeaveTypeName = l.LeaveType.Value.ToString();

            // approver name from unified approver id (manager OR admin)
            if (dto.ApprovedByManagerId.HasValue &&
                userDirectory.TryGetValue(dto.ApprovedByManagerId.Value, out var approverEntry))
            {
                dto.ApprovedByManagerName = approverEntry.DisplayName;
            }

            // DO NOT set dto.AdminId / dto.AdminName
            return dto;
        }

        private List<LeaveResponseDto> AggregateAndMap(
    IEnumerable<StaffLeave> leaves,
    Dictionary<int, string> ruleMap,
    Dictionary<Guid, UserDirectoryEntry> userDirectory)
        {
            var groups = leaves
                .GroupBy(l => new
                {
                    l.UserId,
                    l.AppliedOn,
                    Reason = l.Reason ?? string.Empty,
                    Status = l.Status ?? string.Empty,
                    l.LeaveType,
                    Username = l.Username ?? string.Empty
                })
                .OrderByDescending(g => g.Key.AppliedOn)
                .ToList();

            var rows = new List<LeaveResponseDto>(groups.Count);

            foreach (var g in groups)
            {
                Guid? userId = g.Key.UserId;

                // employee info
                string? employeeName;
                string? empId;
                if (userId.HasValue && userDirectory.TryGetValue(userId.Value, out var entry))
                {
                    employeeName = !string.IsNullOrWhiteSpace(entry.DisplayName)
                        ? entry.DisplayName
                        : (string.IsNullOrWhiteSpace(g.Key.Username) ? null : g.Key.Username);
                    empId = string.IsNullOrWhiteSpace(entry.EmpId) ? null : entry.EmpId;
                }
                else
                {
                    employeeName = string.IsNullOrWhiteSpace(g.Key.Username) ? null : g.Key.Username;
                    empId = null;
                }

                // leave type name
                int? leaveTypeId = g.Key.LeaveType;
                string? leaveTypeName = null;
                if (leaveTypeId.HasValue &&
                    ruleMap.TryGetValue(leaveTypeId.Value, out var lt) &&
                    !string.IsNullOrWhiteSpace(lt))
                    leaveTypeName = lt;
                else if (leaveTypeId.HasValue)
                    leaveTypeName = leaveTypeId.Value.ToString();

                // dates & totals
                var startDate = g.Min(x => x.StrtDate);
                var endDate = g.Max(x => x.EndDate);
                var appliedOn = g.Min(x => x.AppliedOn);
                var totalDays = g.Sum(x => x.Days ?? 0f);

                // choose approver: first try ApprovedByManagerId; otherwise fall back to AdminId (unified)
                var ordered = g.OrderByDescending(x => x.ManagerDecisionDate ?? x.AdminDecisionDate ?? x.AppliedOn).ToList();

                Guid? approverId =
                    ordered.FirstOrDefault(x => x.ApprovedByManagerId.HasValue)?.ApprovedByManagerId
                    ?? ordered.FirstOrDefault(x => x.AdminId.HasValue)?.AdminId; // fallback

                string? approverName = null;
                if (approverId.HasValue && userDirectory.TryGetValue(approverId.Value, out var approverEntry))
                    approverName = approverEntry.DisplayName;

                rows.Add(new LeaveResponseDto
                {
                    Id = g.OrderByDescending(x => x.Id).First().Id,
                    LeaveType = leaveTypeId,
                    LeaveTypeName = leaveTypeName,
                    StartDate = startDate,
                    EndDate = endDate,
                    SelectHalf1 = g.OrderBy(x => x.StrtDate).First().SelectHalf1,
                    SelectHalf2 = g.OrderBy(x => x.StrtDate).Last().SelectHalf2,
                    Reason = g.Key.Reason,
                    AppliedOn = appliedOn,
                    Status = string.IsNullOrWhiteSpace(g.Key.Status) ? null : g.Key.Status,
                    CancelRequested = g.Any(x => x.CancelRequested),
                    UserId = userId,
                    Username = g.Key.Username,
                    EmployeeName = employeeName,
                    EmpId = empId,
                    Days = totalDays,

                    // unified approver in the DTO
                    ApprovedByManagerId = approverId,
                    ApprovedByManagerName = approverName

                    // DO NOT set AdminId/AdminName here
                });
            }

            return rows;
        }


        private Task<bool> IsManagerMappedAsync(Guid managerId, Guid employeeId)
        {
            return _db.ReportingManagersMap
                .AsNoTracking()
                .AnyAsync(rm => rm.ManagerId == managerId
                                && rm.EmployeeId == employeeId
                                && (rm.ManagerType == 0 || rm.ManagerType == 1));
        }

        //private List<LeaveResponseDto> AggregateAndMap(IEnumerable<StaffLeave> leaves, Dictionary<int, string> ruleMap, Dictionary<Guid, UserDirectoryEntry> userDirectory)
        //{
        //    var groups = leaves
        //        .GroupBy(l => new
        //        {
        //            l.UserId,
        //            l.AppliedOn,
        //            Reason = l.Reason ?? string.Empty,
        //            Status = l.Status ?? string.Empty,
        //            l.LeaveType,
        //            Username = l.Username ?? string.Empty
        //        })
        //        .OrderByDescending(g => g.Key.AppliedOn)
        //        .ToList();

        //    var rows = new List<LeaveResponseDto>(groups.Count);
        //    foreach (var g in groups)
        //    {
        //        var userId = g.Key.UserId;
        //        Guid? maybeUser = userId;

        //        string? employeeName = null;
        //        string? empId = null;
        //        if (maybeUser.HasValue && userDirectory != null && userDirectory.TryGetValue(maybeUser.Value, out var entry))
        //        {
        //            employeeName = !string.IsNullOrWhiteSpace(entry.DisplayName)
        //                ? entry.DisplayName
        //                : (string.IsNullOrWhiteSpace(g.Key.Username) ? null : g.Key.Username);

        //            empId = string.IsNullOrWhiteSpace(entry.EmpId) ? null : entry.EmpId;
        //        }
        //        else
        //        {
        //            employeeName = string.IsNullOrWhiteSpace(g.Key.Username) ? null : g.Key.Username;
        //            empId = null;
        //        }

        //        int? leaveTypeId = g.Key.LeaveType;
        //        string? leaveTypeName = null;
        //        if (leaveTypeId.HasValue && ruleMap != null && ruleMap.TryGetValue(leaveTypeId.Value, out var lt) && !string.IsNullOrWhiteSpace(lt))
        //            leaveTypeName = lt;
        //        else if (leaveTypeId.HasValue)
        //            leaveTypeName = leaveTypeId.Value.ToString();

        //        var startDate = g.Min(x => x.StrtDate);
        //        var endDate = g.Max(x => x.EndDate);
        //        var appliedOn = g.Min(x => x.AppliedOn);
        //        var totalDays = g.Sum(x => x.Days ?? 0f);

        //        rows.Add(new LeaveResponseDto
        //        {
        //            Id = g.OrderByDescending(x => x.Id).First().Id,
        //            LeaveType = leaveTypeId,
        //            LeaveTypeName = leaveTypeName,
        //            StartDate = startDate,
        //            EndDate = endDate,
        //            SelectHalf1 = g.OrderBy(x => x.StrtDate).First().SelectHalf1,
        //            SelectHalf2 = g.OrderBy(x => x.StrtDate).Last().SelectHalf2,
        //            Reason = g.Key.Reason,
        //            AppliedOn = appliedOn,
        //            Status = string.IsNullOrWhiteSpace(g.Key.Status) ? null : g.Key.Status,
        //            CancelRequested = g.Any(x => x.CancelRequested),
        //            UserId = maybeUser,
        //            Username = g.Key.Username,
        //            EmployeeName = employeeName,
        //            Days = totalDays,
        //            EmpId = empId
        //        });
        //    }

        //    return rows;
        //}

        // Directory (name + EmpId)
        private sealed class UserDirectoryEntry
        {
            public string? DisplayName { get; set; }
            public string? EmpId { get; set; }
        }

        private sealed record Segment(DateTime Day, StaffLeave.SelectHalf S1, StaffLeave.SelectHalf S2, double Units);

        private static IEnumerable<DateTime> DaysInclusive(DateTime start, DateTime end)
        {
            for (var d = start.Date; d <= end.Date; d = d.AddDays(1))
                yield return d;
        }

        private List<Segment> BuildSegments(DateTime start, DateTime end, StaffLeave.SelectHalf s1, StaffLeave.SelectHalf s2)
        {
            var segments = new List<Segment>();

            foreach (var d in DaysInclusive(start, end))
            {
                StaffLeave.SelectHalf dayS1;
                StaffLeave.SelectHalf dayS2;
                double dayUnits;

                if (start == end)
                {
                    if (s1 == StaffLeave.SelectHalf.FirstHalf && s2 == StaffLeave.SelectHalf.FirstHalf)
                    { dayS1 = dayS2 = StaffLeave.SelectHalf.FirstHalf; dayUnits = 0.5; }
                    else if (s1 == StaffLeave.SelectHalf.FirstHalf && s2 == StaffLeave.SelectHalf.SecondHalf)
                    { dayS1 = StaffLeave.SelectHalf.FirstHalf; dayS2 = StaffLeave.SelectHalf.SecondHalf; dayUnits = 1.0; }
                    else
                    { dayS1 = dayS2 = StaffLeave.SelectHalf.SecondHalf; dayUnits = 0.5; }
                }
                else
                {
                    if (d == start)
                    {
                        if (s1 == StaffLeave.SelectHalf.SecondHalf)
                        { dayS1 = dayS2 = StaffLeave.SelectHalf.SecondHalf; dayUnits = 0.5; }
                        else
                        { dayS1 = StaffLeave.SelectHalf.FirstHalf; dayS2 = StaffLeave.SelectHalf.SecondHalf; dayUnits = 1.0; }
                    }
                    else if (d == end)
                    {
                        if (s2 == StaffLeave.SelectHalf.FirstHalf)
                        { dayS1 = dayS2 = StaffLeave.SelectHalf.FirstHalf; dayUnits = 0.5; }
                        else
                        { dayS1 = StaffLeave.SelectHalf.FirstHalf; dayS2 = StaffLeave.SelectHalf.SecondHalf; dayUnits = 1.0; }
                    }
                    else
                    {
                        dayS1 = StaffLeave.SelectHalf.FirstHalf;
                        dayS2 = StaffLeave.SelectHalf.SecondHalf;
                        dayUnits = 1.0;
                    }
                }

                segments.Add(new Segment(d, dayS1, dayS2, dayUnits));
            }

            return segments;
        }

        private static (DateTime From, DateTime To) GetMonthWindow(DateTime anyDay)
        {
            var from = new DateTime(anyDay.Year, anyDay.Month, 1);
            var to = from.AddMonths(1).AddTicks(-1);
            return (from, to);
        }

        private static string MonthKey(DateTime d) => $"{d:yyyy-MM}";

        private async Task<Dictionary<string, double>> BuildMonthlyAllowanceMapAsync(
            Guid userId,
            int? leaveTypeId,
            CompanyRules matchedRule,
            IEnumerable<Segment> segments)
        {
            var result = new Dictionary<string, double>();
            int? explicitCap = matchedRule.MaximumLeavesAllowedInMonth;
            int? inferredCap = null;

            if (explicitCap == null && matchedRule.CreditableAccrual == true
                && matchedRule.AccrualFrequency == AccrualFrequency.Monthly
                && matchedRule.Days is int annual && annual > 0)
            {
                inferredCap = Math.Max(0, annual / 12);
            }

            var months = segments.Select(s => MonthKey(s.Day)).Distinct().ToList();

            foreach (var key in months)
            {
                var year = int.Parse(key[..4]);
                var month = int.Parse(key[5..7]);
                var start = new DateTime(year, month, 1);
                var end = start.AddMonths(1).AddTicks(-1);

                int? cap = explicitCap ?? inferredCap;

                if (cap == null)
                {
                    result[key] = double.PositiveInfinity;
                    continue;
                }

                var monthUsed = await _db.StaffLeave
                    .AsNoTracking()
                    .Where(l => l.UserId == userId
                                && l.LeaveType == leaveTypeId
                                && l.StrtDate >= start && l.StrtDate <= end
                                && l.Days != null
                                && (l.Status == null
                                    || !EF.Functions.Like(l.Status, "Rejected")
                                    && !EF.Functions.Like(l.Status, "Cancelled")))
                    .SumAsync(l => (double?)l.Days!) ?? 0.0;

                result[key] = Math.Max(0.0, cap.Value - monthUsed);
            }

            return result;
        }

        // Enforces global and per-month caps; may downgrade to 0.5 if needed.
        private async Task<double> AddLeavesForSegmentsAsync(
            Guid userId,
            int? leaveTypeId,
            string reason,
            Guid? managerId,
            List<Segment> segments,
            double unitsToApply,
            DateTime appliedOnStamp,
            Dictionary<string, double>? perMonthRemaining // null = unlimited
        )
        {
            double applied = 0.0;

            foreach (var seg in segments)
            {
                if (applied >= unitsToApply) break;

                var key = MonthKey(seg.Day);
                double monthRemain = perMonthRemaining != null
                    ? (perMonthRemaining.TryGetValue(key, out var m) ? m : double.PositiveInfinity)
                    : double.PositiveInfinity;

                if (monthRemain <= 0.0) continue;

                double units = seg.Units;
                var s1 = seg.S1;
                var s2 = seg.S2;

                double remainingGlobal = unitsToApply - applied;
                double allowed = Math.Min(units, Math.Min(remainingGlobal, monthRemain));

                if (allowed <= 0.0) continue;
                if (allowed < units)
                {
                    allowed = 0.5;
                    s1 = s2 = StaffLeave.SelectHalf.FirstHalf;
                }

                var sameDay = await _db.StaffLeave
                    .Where(l => l.UserId == userId
                                && l.StrtDate.HasValue && l.StrtDate.Value.Date == seg.Day
                                && l.Days != null
                                && (l.CancelRequested != true)
                                && (l.Status == null || (!EF.Functions.Like(l.Status, "Rejected") && !EF.Functions.Like(l.Status, "Cancelled"))))
                    .ToListAsync();

                var hasFull = sameDay.Any(e => (e.Days ?? 0) == 1);
                var hasFirst = sameDay.Any(e => e.SelectHalf1 == StaffLeave.SelectHalf.FirstHalf);
                var hasSecond = sameDay.Any(e => e.SelectHalf2 == StaffLeave.SelectHalf.SecondHalf);

                if (hasFull) continue;
                if (Math.Abs(allowed - 1.0) < 1e-9 && (hasFirst || hasSecond)) continue;
                if (Math.Abs(allowed - 0.5) < 1e-9)
                {
                    if (s1 == StaffLeave.SelectHalf.FirstHalf && hasFirst) continue;
                    if (s1 == StaffLeave.SelectHalf.SecondHalf && hasSecond) continue;
                }

                var entity = new StaffLeave
                {
                    LeaveType = leaveTypeId,
                    StrtDate = seg.Day,
                    EndDate = seg.Day,
                    Reason = reason,
                    UserId = userId,
                    AppliedOn = appliedOnStamp,
                    Status = "Pending",
                    SelectHalf1 = s1,
                    SelectHalf2 = s2,
                    Days = (float)allowed,
                    ManagerApprovalStatus = "Pending",
                    AdminApprovalStatus = "Pending",
                    ManagerId = managerId
                };

                _db.StaffLeave.Add(entity);

                applied += allowed;

                if (perMonthRemaining != null && perMonthRemaining.ContainsKey(key) && !double.IsPositiveInfinity(perMonthRemaining[key]))
                {
                    perMonthRemaining[key] = Math.Max(0.0, perMonthRemaining[key] - allowed);
                }
            }

            return applied;
        }

        private async Task<int?> GetLossOfPayRuleIdAsync()
        {
            var lop = await _db.CompanyRules.AsNoTracking()
                .OrderBy(r => r.Id)
                .FirstOrDefaultAsync(r => r.LeaveName != null && EF.Functions.Like(r.LeaveName, "%Loss%Of%Pay%"));
            return lop?.Id;
        }

        private async Task<Dictionary<Guid, UserDirectoryEntry>> FetchUserDirectoryAsync(IEnumerable<Guid> userIds)
        {
            var ids = userIds?.Where(id => id != Guid.Empty).Distinct().ToList() ?? new List<Guid>();
            var result = new Dictionary<Guid, UserDirectoryEntry>();
            if (!ids.Any()) return result;

            var tasks = ids.Select(async (Guid uid) =>
            {
                try
                {
                    var res = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{uid}");
                    if (res?.Success == true && res.Data != null)
                    {
                        var parts = new[] { res.Data.FirstName, res.Data.MiddleName, res.Data.LastName }
                            .Where(p => !string.IsNullOrWhiteSpace(p))
                            .ToArray();

                        var displayName = parts.Length > 0
                            ? string.Join(" ", parts)
                            : (res.Data.employeeId ?? res.Data.FirstName ?? string.Empty);

                        string? empId = string.IsNullOrWhiteSpace(res.Data.employeeId) ? null : res.Data.employeeId?.Trim();

                        return (uid, new UserDirectoryEntry
                        {
                            DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName,
                            EmpId = string.IsNullOrWhiteSpace(empId) ? null : empId
                        });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "FetchUserDirectoryAsync: failed to fetch user {Uid} from SMS", uid);
                }
                return (uid, (UserDirectoryEntry?)null);
            }).ToList();

            var completed = await Task.WhenAll(tasks);
            foreach (var pair in completed)
            {
                if (pair.Item2 != null)
                    result[pair.Item1] = pair.Item2!;
            }

            return result;
        }

        private async Task<Dictionary<int, string>> BuildRuleMapAsync(IEnumerable<StaffLeave> leaves)
        {
            var ids = leaves
                .Select(l => l.LeaveType)
                .Where(x => x.HasValue)
                .Select(x => x!.Value)
                .Distinct()
                .ToList();

            if (ids.Count == 0)
                return new Dictionary<int, string>();

            return await _db.CompanyRules
                .AsNoTracking()
                .Where(cr => ids.Contains(cr.Id))
                .ToDictionaryAsync(cr => cr.Id, cr => cr.LeaveName ?? string.Empty);
        }

        public async Task<Result<bool>> RejectLeaveAsync(int leaveId, Guid managerId, string rejectionReason)
        {
            // Backward-compatible alias: delegate to manager reject logic
            return await ManagerRejectLeaveAsync(leaveId, managerId, rejectionReason);
        }
        public async Task<Result<bool>> ApproveLeaveAsync(int leaveId, Guid managerId, string? approvalComment = null)
        {
            // Backward-compatible alias: delegate to manager approve logic
            return await ManagerApproveLeaveAsync(leaveId, managerId, approvalComment);
        }
        public async Task<Result<bool>> ManagerRevertLeaveAsync(int leaveId, Guid managerId, string? comment = null)
        {
            try
            {
                var seed = await _db.StaffLeave.FindAsync(leaveId);
                if (seed == null)
                    return new() { Success = false, Message = "Leave application not found.", StatusCode = "404", Data = false };
                if (seed.CancelRequested)
                    return new() { Success = false, Message = "Cannot revert a leave that has cancellation requested.", StatusCode = "400", Data = false };
                if (!seed.UserId.HasValue)
                    return new() { Success = false, Message = "Leave has no employee associated.", StatusCode = "409", Data = false };

                // authorize (same logic you had)
                bool authorized =
                    (seed.ManagerId.HasValue && seed.ManagerId.Value == managerId) ||
                    await IsManagerMappedAsync(managerId, seed.UserId.Value) ||
                    await VerifyManagerAuthorityAsync(managerId, seed.UserId.Value);
                if (!authorized) return new() { Success = false, Message = "You are not authorized to revert this leave application.", StatusCode = "403", Data = false };

                // inline group fetch
                var group = await _db.StaffLeave
                    .Where(l => l.UserId == seed.UserId && l.AppliedOn == seed.AppliedOn && l.CancelRequested != true)
                    .ToListAsync();

                var today = DateTime.Today;
                var dateVals = group
                    .Select(r => (r.StrtDate ?? r.EndDate)?.Date)
                    .Where(d => d.HasValue)
                    .Select(d => d!.Value)
                    .ToList();

                if (dateVals.Count > 0)
                {
                    var startDate = dateVals.Min();
                    var endDate = dateVals.Max();

                    if (startDate <= today)
                    {
                        _logger.LogInformation("ManagerRevert blocked: leave contains today/past date. AppliedOn={AppliedOn}, UserId={UserId}, ManagerId={ManagerId}",
                            seed.AppliedOn, seed.UserId, managerId);

                        return new()
                        {
                            Success = false,
                            StatusCode = "409",
                            Data = false,
                            Message = "The leave date is today or has passed, so it cannot be reverted."
                        };
                    }

                    // NEW: Block revert if attendance records exist for the date range
                    var startDo = DateOnly.FromDateTime(startDate);
                    var endDo = DateOnly.FromDateTime(endDate);

                    var attendanceExists = await _db.Punches
                        .AsNoTracking()
                        .AnyAsync(p =>
                            p.UserId == seed.UserId.Value
                            && p.AttendanceDate >= startDo
                            && p.AttendanceDate <= endDo
                            && (p.IsFirstClockedIn || p.IsSecondClockedIn || p.IsFirstClockedOut || p.IsSecondClockedOut
                                || p.WorkDuration != null || p.IsWeekWork || p.IsHolidayWork));

                    if (attendanceExists)
                    {
                        _logger.LogInformation("ManagerRevert blocked: attendance exists for application AppliedOn={AppliedOn}, UserId={UserId}, ManagerId={ManagerId}",
                            seed.AppliedOn, seed.UserId, managerId);

                        return new()
                        {
                            Success = false,
                            StatusCode = "409",
                            Data = false,
                            Message = "Attendance for this date has already been recorded, so the leave cannot be reverted."
                        };
                    }
                }

                // if any part processed by admin, block revert
                if (group.Any(r =>
                    string.Equals(r.AdminApprovalStatus, "Approved", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(r.AdminApprovalStatus, "Rejected", StringComparison.OrdinalIgnoreCase)))
                {
                    return new()
                    {
                        Success = false,
                        Message = "Cannot revert because admin has already processed this request.",
                        StatusCode = "409",
                        Data = false
                    };
                }

                var now = DateTime.UtcNow;
                int reverted = 0;

                using var tx = await _db.Database.BeginTransactionAsync();

                foreach (var row in group)
                {
                    bool alreadyPending =
                        string.Equals(row.ManagerApprovalStatus, "Pending", StringComparison.OrdinalIgnoreCase) &&
                        (row.Status == null || string.Equals(row.Status, "Pending", StringComparison.OrdinalIgnoreCase));

                    if (alreadyPending) continue;

                    if (!row.ManagerId.HasValue) row.ManagerId = managerId; // keep owner if missing

                    // clear who approved/rejected at manager layer
                    row.ApprovedByManagerId = null;

                    // manager layer → Pending
                    row.ManagerApprovalStatus = "Pending";
                    row.ManagerComment = comment;             // optional note for audit
                    row.ManagerRejectionReason = null;
                    row.ManagerDecisionDate = now;

                    // overall status → Pending
                    row.Status = "Pending";
                    row.Rejected = false;

                    // if we used a "Manager:" prefix for rejection reasons, clear it safely
                    if (!string.IsNullOrWhiteSpace(row.RejectionReason) &&
                        row.RejectionReason.TrimStart().StartsWith("Manager:", StringComparison.OrdinalIgnoreCase))
                    {
                        row.RejectionReason = null;
                    }

                    reverted++;
                }

                if (reverted == 0)
                    return new() { Success = true, Message = "Leave is already pending.", StatusCode = "200", Data = true };

                await _db.SaveChangesAsync();
                await tx.CommitAsync();

                _logger.LogInformation(
                    "Leave application (AppliedOn={AppliedOn}, UserId={UserId}) reverted by manager {ManagerId}. Rows updated: {Count}",
                    seed.AppliedOn, seed.UserId, managerId, reverted);

                return new() { Success = true, Message = $"Leave reverted to Pending ({reverted} day(s)).", StatusCode = "200", Data = true };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reverting leave {LeaveId} by manager {ManagerId}", leaveId, managerId);
                return new() { Success = false, Message = "An error occurred while reverting the leave application.", StatusCode = "500", Data = false };
            }
        }


        public async Task<int> AutoApprovePendingLeavesForDateAsync(DateTime date)
        {
            const string Pending = "Pending";
            const string Approved = "Approved";
            const string Rejected = "Rejected";

            var target = date.Date;

            // Your StaffLeave rows are per day, so StrtDate == EndDate for each segment
            var leaves = await _db.StaffLeave
                .Where(l =>
                    l.StrtDate.HasValue &&
                    l.StrtDate.Value.Date == target &&
                    !l.CancelRequested &&
                    (l.Status == null || l.Status == Pending) &&
                    (l.ManagerApprovalStatus == null || l.ManagerApprovalStatus == Pending) &&
                    (l.AdminApprovalStatus == null || l.AdminApprovalStatus == Pending))
                .ToListAsync();

            if (!leaves.Any())
                return 0;

            var now = DateTime.UtcNow;
            int affected = 0;

            using var tx = await _db.Database.BeginTransactionAsync();

            try
            {
                foreach (var row in leaves)
                {
                    // Skip any row that somehow became terminal in the meantime
                    if (string.Equals(row.Status, Approved, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(row.Status, Rejected, StringComparison.OrdinalIgnoreCase))
                        continue;

                    row.Status = Approved;
                    row.ManagerApprovalStatus = Approved;
                    row.AdminApprovalStatus = Approved;
                    row.Rejected = false;
                    row.RejectionReason = null;

                    // mark audit stamps if you want
                    row.ManagerDecisionDate ??= now;
                    row.AdminDecisionDate ??= now;

                    // optionally you can set a special "system" approver here if you have one
                    // row.ApprovedByManagerId = <system user guid>;

                    affected++;

                    // if LOP, push into payroll
                    await AddApprovedLopToPayrollAsync(row);
                }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }

            _logger.LogInformation("Auto-approved {Count} leave row(s) for date {Date}", affected, target);
            return affected;
        }

        public async Task<IEnumerable<LeaveResponseDto>> GetTeamLeavesAsync(Guid managerId)
        {
            // Example implementation: fetch all leaves for users reporting to this manager
            var teamUserIds = await _db.ReportingManagersMap
                .AsNoTracking()
                .Where(rm => rm.ManagerId == managerId)
                .Select(rm => rm.EmployeeId)
                .Distinct()
                .ToListAsync();

            if (!teamUserIds.Any())
                return Enumerable.Empty<LeaveResponseDto>();

            var leaves = await _db.StaffLeave
                .AsNoTracking()
                .Where(l => l.UserId.HasValue && teamUserIds.Contains(l.UserId.Value)
                            && (l.CancelRequested != true)
                            && (l.Status == null || !EF.Functions.Like(l.Status, "Cancelled")))
                .OrderByDescending(l => l.AppliedOn)
                .ToListAsync();

            var leaveTypeIds = leaves
                .Select(e => e.LeaveType)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToList();

            var ruleMap = leaveTypeIds.Count > 0
                ? await _db.CompanyRules
                    .AsNoTracking()
                    .Where(cr => leaveTypeIds.Contains(cr.Id))
                    .ToDictionaryAsync(cr => cr.Id, cr => cr.LeaveName ?? string.Empty)
                : new Dictionary<int, string>();

            var userDirectory = await FetchUserDirectoryAsync(teamUserIds);

            return AggregateAndMap(leaves, ruleMap, userDirectory);
        }

        public async Task<IEnumerable<LeaveResponseDto>> GetPendingLeavesForManagerAsync(Guid managerId)
        {
            // Example: fetch all leaves for users reporting to this manager that are pending manager approval
            var teamUserIds = await _db.ReportingManagersMap
                .AsNoTracking()
                .Where(rm => rm.ManagerId == managerId)
                .Select(rm => rm.EmployeeId)
                .Distinct()
                .ToListAsync();

            if (!teamUserIds.Any())
                return Enumerable.Empty<LeaveResponseDto>();

            var pendingLeaves = await _db.StaffLeave
                .AsNoTracking()
                .Where(l => l.UserId.HasValue && teamUserIds.Contains(l.UserId.Value)
                            && (l.ManagerApprovalStatus == "Pending" || l.ManagerApprovalStatus == null)
                            && (l.CancelRequested != true)
                            && (l.Status == null || !EF.Functions.Like(l.Status, "Cancelled")))
                .OrderByDescending(l => l.AppliedOn)
                .ToListAsync();

            var leaveTypeIds = pendingLeaves
                .Select(e => e.LeaveType)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToList();

            var ruleMap = leaveTypeIds.Count > 0
                ? await _db.CompanyRules
                    .AsNoTracking()
                    .Where(cr => leaveTypeIds.Contains(cr.Id))
                    .ToDictionaryAsync(cr => cr.Id, cr => cr.LeaveName ?? string.Empty)
                : new Dictionary<int, string>();

            var userDirectory = await FetchUserDirectoryAsync(teamUserIds);

            return AggregateAndMap(pendingLeaves, ruleMap, userDirectory);
        }


        // export option
        // export option
        public async Task<byte[]> ExportAllLeavesToCsvAsync(int schoolId)
        {
            // Get users from SMS for the specific school
            var allUsersResult = await _userClient.GetAsync<Result<List<UserResponse>>>($"{ApiConstants.GetAllUsers}/{schoolId}");

            if (allUsersResult?.Success != true || allUsersResult.Data == null)
            {
                // If we can't get users from SMS, return empty CSV
                return BuildLeaveCsv(Enumerable.Empty<LeaveResponseDto>());
            }

            // Get user IDs for the specific school
            var schoolUserIds = allUsersResult.Data
                .Where(u => u.Id.HasValue)
                .Select(u => u.Id!.Value)
                .ToHashSet();

            if (!schoolUserIds.Any())
            {
                // No users found for this school, return empty CSV
                return BuildLeaveCsv(Enumerable.Empty<LeaveResponseDto>());
            }

            // Get all leaves and filter by school users
            var allLeaves = await GetAllAsync();
            var leavesForSchool = allLeaves
                .Where(l => l.UserId.HasValue && schoolUserIds.Contains(l.UserId.Value));

            return BuildLeaveCsv(leavesForSchool);
        }

      
        private byte[] BuildLeaveCsv(IEnumerable<LeaveResponseDto> leaves)
        {
            var sb = new StringBuilder();

            // Header row
            sb.AppendLine(string.Join(",",
                Csv("ApplicationId"),
                Csv("EmployeeId"),
                Csv("EmployeeName"),
                Csv("LeaveType"),
                Csv("StartDate"),
                Csv("EndDate"),
                Csv("Days"),
                Csv("Status"),
                Csv("Approver"),
                Csv("AppliedOn"),
                Csv("Reason")
                //Csv("CancelRequested")
            ));

            // Data rows
            foreach (var l in leaves)
            {
                sb.AppendLine(string.Join(",",
                    Csv(l.Id),
                    Csv(l.EmpId),
                    Csv(l.EmployeeName),
                    Csv(l.LeaveTypeName ?? l.LeaveType?.ToString()),
                    Csv(l.StartDate?.ToString("yyyy-MM-dd")),
                    Csv(l.EndDate?.ToString("yyyy-MM-dd")),
                    Csv(l.Days),
                    Csv(l.Status),
                    Csv(l.ApprovedByManagerName),
                    Csv(l.AppliedOn?.ToString("yyyy-MM-dd HH:mm")),
                    Csv(l.Reason)
                    //Csv(l.CancelRequested == true ? "Yes" : "No")
                ));
            }

            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        private static string Csv(object? value)
        {
            if (value == null) return "";

            var s = value.ToString() ?? "";

            if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
            {
                s = s.Replace("\"", "\"\""); 
                s = $"\"{s}\"";
            }

            return s;
        }


    }

}

