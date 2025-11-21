using HRMS.Entity.DTO.AttendanceDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Linq;

namespace HRMS.Services.Repositories
{
    public class PayrollAttendanceService : IPayrollAttendanceService
    {
        private readonly ApplicationDbContext _db;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<PayrollAttendanceService> _logger;

        public PayrollAttendanceService(
            ApplicationDbContext db,
            IGenericUserClientRepository userClient,
            ILogger<PayrollAttendanceService> logger)
        {
            _db = db;
            _userClient = userClient;
            _logger = logger;
        }

        // ===================== Helper: Save to PayrollAttendance =====================
        private async Task<(decimal absentRate, decimal anomalyRate)> GetEffectiveRatesAsync(int schoolId, CancellationToken ct = default)
        {
            // Prefer a real UpdatedAt/ModifiedAt if you have it; fallback to Id desc
            var rule = await _db.AttendanceRules
                .AsNoTracking()
                .Where(r => r.SchoolId == schoolId)
                .OrderByDescending(r => r.Id)
                .FirstOrDefaultAsync(ct);

            // - Absent defaults to 1 day per absent if no rule present.
            // - Anomaly defaults to 0 unless tracking is enabled AND a value is provided.
            var absentRate = rule?.AbsentDeductionPerAbsent ?? 0m;
            var anomalyRate = (rule?.EnableAnomalyTracking ?? false)
                ? (rule?.AnomalyDeductionPerAnomaly ?? 0m)
                : 0m;

            return (absentRate, anomalyRate);
        }

        private async Task<Dictionary<Guid, decimal>> GetApprovedLopLeaveDaysAsync(
            int schoolId,
            int year,
            int month,
            IEnumerable<Guid> userScope,
            CancellationToken ct = default)
        {
            var query =
                from sl in _db.Set<StaffLeave>().AsNoTracking()
                join cr in _db.Set<CompanyRules>().AsNoTracking() on sl.LeaveType equals cr.Id
                where
                    sl.UserId.HasValue &&
                    userScope.Contains(sl.UserId.Value) &&
                    cr.SchoolId == schoolId &&
                    cr.LossOfPay == true &&

                    // Approved leave
                    (sl.Status != null && sl.Status == "Approved") &&

                    // Attribute to the month of the LEAVE (start date preferred; sensible fallbacks)
                    ((sl.StrtDate ?? sl.EndDate ?? sl.AdminDecisionDate ?? sl.CreatedDate).HasValue) &&
                    ((sl.StrtDate ?? sl.EndDate ?? sl.AdminDecisionDate ?? sl.CreatedDate)!.Value.Year == year) &&
                    ((sl.StrtDate ?? sl.EndDate ?? sl.AdminDecisionDate ?? sl.CreatedDate)!.Value.Month == month)

                group sl by sl.UserId!.Value into g
                // SUM the exact Days applied (0.5, 1.0, etc.)
                select new { UserId = g.Key, Days = g.Sum(x => (decimal)(x.Days ?? 0f)) };

            var list = await query.ToListAsync(ct);
            return list.ToDictionary(x => x.UserId, x => x.Days);
        }

        private async Task<int> SavePayrollAttendanceAsync(
    Guid userId,
    int year,
    int month,
    int absentDays,
    decimal lopDays,
    int anomalies,
    List<string> absentDates,
    decimal lossOfPayLeaveCount)
        {
            try
            {
                _logger.LogInformation("Saving PayrollAttendance for User {UserId}, Year {Year}, Month {Month}", userId, year, month);
                lopDays = Math.Max(0m, lopDays);
                var existing = await _db.PayrollAttendances
                    .FirstOrDefaultAsync(a => a.UserId == userId && a.Year == year && a.Month == month);

                if (existing != null)
                {
                    _logger.LogInformation("Existing PayrollAttendance found for user {UserId}. Updating record Id {Id}", userId, existing.Id);

                    existing.AbsentDays = absentDays;
                    existing.OutstandingAnomalies = anomalies;
                    existing.LopDays = lopDays;
                    existing.LossOfPayLeaveCount = lossOfPayLeaveCount;
                    existing.AbsentDates = string.Join(",", absentDates);
                    existing.UpdatedAt = DateTime.UtcNow;

                    _db.PayrollAttendances.Update(existing);
                    await _db.SaveChangesAsync();

                    return existing.Id;
                }
                else
                {
                    _logger.LogInformation("Creating new PayrollAttendance for user {UserId}", userId);

                    var entity = new PayrollAttendance
                    {
                        UserId = userId,
                        Year = year,
                        Month = month,
                        AbsentDays = absentDays,
                        OutstandingAnomalies = anomalies,
                        LopDays = lopDays,
                        LossOfPayLeaveCount = lossOfPayLeaveCount,
                        AbsentDates = string.Join(",", absentDates),
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = null
                    };

                    var entry = _db.PayrollAttendances.Add(entity);
                    await _db.SaveChangesAsync();
                    await _db.Entry(entry.Entity).ReloadAsync();

                    return entry.Entity.Id;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving PayrollAttendance for user {UserId}", userId);
                throw;
            }
        }


        // ===================== GET ALL by SchoolId =====================
        public async Task<Result<List<AttendanceSummaryDto>>> GetMonthlyAttendanceBySchoolAsync(
    int schoolId,
    int year,
    int month)
        {
            try
            {
                _logger.LogInformation("Fetching Payroll Attendance for School {SchoolId} - {Month}/{Year}", schoolId, month, year);

                // 1) Load users of the school
                var userRes = await _userClient.GetAsync<Result<List<UserResponse>>>(
                    $"{ApiConstants.GetAllUsers}/{schoolId}?statusFilter=0");

                var users = userRes?.Data ?? new List<UserResponse>();
                if (!users.Any())
                {
                    return new Result<List<AttendanceSummaryDto>>
                    {
                        Success = true,
                        Data = new(),
                        Message = "No users found for this school.",
                        StatusCode = "200"
                    };
                }

                var userMap = users
                    .Where(u => u.Id.HasValue)
                    .ToDictionary(u => u.Id!.Value, u => u);

                var userIds = userMap.Keys.ToList();

                // 2) Effective deduction rates
                var (absentRate, anomalyRate) = await GetEffectiveRatesAsync(schoolId);

                // 3) Punch aggregation for the month
                var monthPunches = await _db.Punches
                    .AsNoTracking()
                    .Where(p => userIds.Contains(p.UserId)
                             && p.AttendanceDate.Year == year
                             && p.AttendanceDate.Month == month)
                    .Select(p => new { p.UserId, p.Status, p.AttendanceDate })
                    .ToListAsync();

                var punchAggByUser = monthPunches
                    .GroupBy(p => p.UserId)
                    .ToDictionary(
                        g => g.Key,
                        g =>
                        {
                            var absentDays = g.Count(x => x.Status == PunchStatus.A);
                            var anomalies = g.Count(x => x.Status == PunchStatus.AN);
                            var absentDates = g.Where(x => x.Status == PunchStatus.A)
                                               .Select(x => x.AttendanceDate
                                                              .ToDateTime(new TimeOnly(0, 0))
                                                              .ToString("yyyy-MM-dd"))
                                               .Distinct()
                                               .ToList();
                            return (absentDays, anomalies, absentDates);
                        });

                // 4) Existing PayrollAttendance rows for this month
                var existingRecords = await _db.PayrollAttendances
                    .Where(a => a.Year == year && a.Month == month && userIds.Contains(a.UserId))
                    .AsNoTracking()
                    .ToListAsync();

                var existingUserIds = existingRecords.Select(r => r.UserId).ToHashSet();
                var missingUserIds = userIds.Where(uid => !existingUserIds.Contains(uid)).ToList();

                // 5) Penalties for ALL users (kept for logic; not removed)
                var penaltiesWithPunch = await (
                    from pl in _db.PenaltyLogs.AsNoTracking()
                    join p in _db.Punches.AsNoTracking() on pl.PunchId equals p.Id into gp
                    from p in gp.DefaultIfEmpty()
                    where pl.UserId != null
                          && userIds.Contains(pl.UserId!.Value)
                          && pl.CreatedAt.Year == year
                          && pl.CreatedAt.Month == month
                    select new
                    {
                        pl.UserId,
                        pl.PenaltyType,
                        pl.AnomalyType,
                        pl.CreatedAt,
                        PunchStatus = p != null ? p.Status : null
                    }
                ).ToListAsync();

                static bool IsAbsentType(string? s) =>
                    !string.IsNullOrWhiteSpace(s) && s.Trim().Equals("Full Day", StringComparison.OrdinalIgnoreCase);

                static bool IsAnomalyType(string? s) =>
                    !string.IsNullOrWhiteSpace(s) && s.Trim().Equals("Anomaly", StringComparison.OrdinalIgnoreCase);

                static bool CountsAsAbsent(PunchStatus? s) => s == PunchStatus.A;
                static bool CountsAsAnomaly(PunchStatus? s) => s == PunchStatus.AN;

                var penaltyByUser = penaltiesWithPunch
                    .GroupBy(x => x.UserId!.Value)
                    .ToDictionary(
                        g => g.Key,
                        g =>
                        {
                            int absentDays = g.Count(e => IsAbsentType(e.PenaltyType) && CountsAsAbsent(e.PunchStatus));
                            int anomalies = g.Count(e => IsAnomalyType(e.AnomalyType) && CountsAsAnomaly(e.PunchStatus));

                            var lopPenalty = (absentDays * absentRate) + (anomalies * anomalyRate);

                            var absentDates = g.Where(e => IsAbsentType(e.PenaltyType) && CountsAsAbsent(e.PunchStatus))
                                               .Select(e => e.CreatedAt.ToString("yyyy-MM-dd"))
                                               .Distinct()
                                               .ToList();

                            return (absentDays, anomalies, lopPenalty, absentDates);
                        });

                // 6) LOP leaves (for all & for missing users)
                var lopFromLeavesAll = await GetApprovedLopLeaveDaysAsync(schoolId, year, month, userIds);
                var lopFromLeavesMissing = await GetApprovedLopLeaveDaysAsync(schoolId, year, month, missingUserIds);

                // 7) Create PayrollAttendance rows for users who don't yet have one this month
                foreach (var uid in missingUserIds)
                {
                    int absentDays = 0;
                    int anomalies = 0;
                    List<string> absentDates = new();

                    if (punchAggByUser.TryGetValue(uid, out var pa))
                    {
                        absentDays = pa.absentDays;
                        anomalies = pa.anomalies;
                        absentDates = pa.absentDates ?? new List<string>();
                    }

                    // penalties from punches
                    decimal lopPenaltyFromPunch = (absentDays * absentRate) + (anomalies * anomalyRate);

                    // pure LOP-leave days (applied & approved)
                    var lopLeaves = lopFromLeavesMissing.TryGetValue(uid, out var d) ? d : 0m;

                    var lopTotal = lopPenaltyFromPunch + lopLeaves;

                    // Save with both LopDays and LossOfPayLeaveCount
                    await SavePayrollAttendanceAsync(
                        uid,
                        year,
                        month,
                        absentDays,
                        lopTotal,
                        anomalies,
                        absentDates,
                        lopLeaves);
                }

                // 8) Read back and shape response
                var attendances = await _db.PayrollAttendances
                    .Where(a => a.Year == year && a.Month == month && userIds.Contains(a.UserId))
                    .AsNoTracking()
                    .ToListAsync();

                var deduped = attendances
                    .GroupBy(a => a.UserId)
                    .Select(g => g
                        .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
                        .ThenByDescending(x => x.Id)
                        .First())
                    .ToList();

                var results = deduped.Select(a =>
                {
                    var user = userMap[a.UserId];

                    // Derive Absent/Anomaly from punches for this month (display-only)
                    int absentDays = a.AbsentDays;
                    int anomalies = a.OutstandingAnomalies;
                    List<string> absentDates = (a.AbsentDates ?? string.Empty)
                                                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                                                .ToList();

                    if (punchAggByUser.TryGetValue(a.UserId, out var pa))
                    {
                        absentDays = pa.absentDays;
                        anomalies = pa.anomalies;
                        absentDates = pa.absentDates ?? new List<string>();
                    }

                    var lopDays = a.LopDays;
                    var lopLeaveCount = a.LossOfPayLeaveCount;

                    decimal recomputedFromPunch = 0m;
                    if (punchAggByUser.TryGetValue(a.UserId, out var pa2))
                    {
                        var newAbsent = pa2.absentDays;
                        var newAnom = pa2.anomalies;

                        recomputedFromPunch = (newAbsent * absentRate) + (newAnom * anomalyRate);
                    }

                    var freshLeaves = 0m;
                    if (lopFromLeavesAll.TryGetValue(a.UserId, out var leavesForUser))
                        freshLeaves = leavesForUser;
                    else
                        freshLeaves = lopLeaveCount;

                    // Total LOP = absent/anomaly penalties + approved LOP leaves
                    var recomputedLop = recomputedFromPunch + freshLeaves;
                    lopDays = Math.Max(0m, recomputedLop);

                    return new AttendanceSummaryDto
                    {
                        Id = a.Id,
                        UserId = a.UserId,
                        employeeId = user.employeeId,
                        FirstName = user.FirstName,
                        MiddleName = user.MiddleName ?? "",
                        LastName = user.LastName ?? "",

                        AbsentDays = absentDays,
                        AbsentDates = absentDates,
                        OutstandingAnomalies = anomalies,

                        LopDays = lopDays,
                        LossOfPayLeaveCount = freshLeaves,

                        // if you have appliedAbsentRate / appliedAnomalyRate in DTO,
                        // you can set them from 'absentRate' and 'anomalyRate' if needed:
                        // AppliedAbsentRate = absentRate,
                        // AppliedAnomalyRate = anomalyRate,

                        WfoCount = a.WfoCount,
                        UpdatedAt = a.UpdatedAt
                    };
                }).ToList();

                _logger.LogInformation("Fetched {Count} PayrollAttendance records (recomputed and saved LOP/WFO).", results.Count);

                return new Result<List<AttendanceSummaryDto>>
                {
                    Success = true,
                    Data = results,
                    Message = "Payroll Attendance fetched successfully (recomputed & saved latest LOP).",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving payroll attendance for SchoolId {SchoolId}", schoolId);

                // IMPORTANT: we return a value here so that ALL code paths return
                return new Result<List<AttendanceSummaryDto>>
                {
                    Success = false,
                    Data = new(),
                    Message = "Error fetching payroll attendance.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message } }
                };
            }
        }





        // ===================== UPDATE Attendance =====================
        public async Task<Result<AttendanceSummaryDto>> UpdateAsync(UpdateAttendanceDto dto, int? year = null, int? month = null)
        {
            try
            {
                if ((dto.Id == null) && (dto.UserId == null || year == null || month == null))
                {
                    return new Result<AttendanceSummaryDto>
                    {
                        Success = false,
                        Message = "Provide either Id OR (UserId, Year, Month).",
                        StatusCode = "400"
                    };
                }

                _logger.LogInformation("Updating PayrollAttendance for User {UserId}, Year {Year}, Month {Month}",
                    dto.UserId, year, month);

                // 1) Resolve the target Id
                int id;
                if (dto.Id.HasValue)
                {
                    id = dto.Id.Value;
                }
                else
                {
                    id = await _db.PayrollAttendances
                        .Where(x => x.UserId == dto.UserId!.Value && x.Year == year!.Value && x.Month == month!.Value)
                        .Select(x => x.Id)
                        .FirstOrDefaultAsync();

                    if (id == 0)
                    {
                        return new Result<AttendanceSummaryDto>
                        {
                            Success = false,
                            Message = "Attendance record not found.",
                            StatusCode = "404"
                        };
                    }
                }

                // 2) Attach a stub and mark ONLY the provided fields as modified
                var stub = new PayrollAttendance { Id = id };
                _db.PayrollAttendances.Attach(stub);

                if (dto.LopDays.HasValue)
                {
                    stub.LopDays = Math.Max(0m, dto.LopDays.Value); 
                    _db.Entry(stub).Property(e => e.LopDays).IsModified = true;
                }

                if (dto.WfoCount.HasValue)
                {
                    stub.WfoCount = dto.WfoCount.Value;
                    _db.Entry(stub).Property(e => e.WfoCount).IsModified = true;
                }

                stub.UpdatedAt = DateTime.UtcNow;
                _db.Entry(stub).Property(e => e.UpdatedAt).IsModified = true;

                // 3) Save EXACTLY those fields
                await _db.SaveChangesAsync();

                // 4) Read back fresh to return the updated row
                var entity = await _db.PayrollAttendances.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);

                var updatedDto = new AttendanceSummaryDto
                {
                    Id = entity!.Id,
                    UserId = entity.UserId,
                    AbsentDays = entity.AbsentDays,
                    OutstandingAnomalies = entity.OutstandingAnomalies,
                    LopDays = entity.LopDays,
                    WfoCount = entity.WfoCount,
                    AbsentDates = (entity.AbsentDates ?? string.Empty)
                                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                                    .ToList(),
                    UpdatedAt = entity.UpdatedAt
                };

                return new Result<AttendanceSummaryDto>
                {
                    Success = true,
                    Data = updatedDto,
                    Message = "PayrollAttendance updated successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating PayrollAttendance for user {UserId}", dto.UserId);
                return new Result<AttendanceSummaryDto>
                {
                    Success = false,
                    Message = "Error updating payroll attendance.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }



    }
}
