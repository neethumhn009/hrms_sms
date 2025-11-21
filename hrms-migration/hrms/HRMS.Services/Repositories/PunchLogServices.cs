using HRMS.Entity.DTO.PunchLogDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Repositories
{
    public class PunchLogServices : IPunchLogService
    {
        private readonly IGenericUserClientRepository _userClient;
        private readonly ApplicationDbContext _db;
        private readonly ILogger<PunchLogServices> _logger;

        public PunchLogServices(ApplicationDbContext db, IGenericUserClientRepository userClient, ILogger<PunchLogServices> logger)
        {
            _userClient = userClient ?? throw new ArgumentNullException(nameof(userClient));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _logger = logger;
        }

        // ---------- helpers (unchanged) ----------
        private static string ToHms(TimeSpan? t)
            => t.HasValue ? t.Value.ToString(@"hh\:mm\:ss") : "00:00:00";

        private static DateTime? PickDate(params DateTime?[] options)
            => options.FirstOrDefault(d => d.HasValue);

        private static (TimeSpan work, TimeSpan brk, TimeSpan overtime) ComputeDurations(
            Punch p, DateTime? ruleInDateTime, DateTime? ruleOutDateTime)
        {
            TimeSpan work = TimeSpan.Zero;

            if (p.IsFirstClockedIn && p.IsSecondClockedOut && p.FirstClockInTime.HasValue && p.SecondClockOutTime.HasValue)
                work = p.SecondClockOutTime.Value - p.FirstClockInTime.Value;
            else if (p.IsFirstClockedIn && p.IsFirstClockedOut && p.FirstClockInTime.HasValue && p.FirstClockOutTime.HasValue)
                work = p.FirstClockOutTime.Value - p.FirstClockInTime.Value;

            TimeSpan brk = TimeSpan.Zero;
            if (p.IsFirstClockedOut && p.IsSecondClockedIn && p.FirstClockOutTime.HasValue && p.SecondClockInTime.HasValue)
            {
                brk = p.SecondClockInTime.Value - p.FirstClockOutTime.Value;
                if (work >= brk) work -= brk; else work = brk - work;
            }

            TimeSpan ot = TimeSpan.Zero;
            if (ruleInDateTime.HasValue && ruleOutDateTime.HasValue)
            {
                var regular = ruleOutDateTime.Value - ruleInDateTime.Value;
                if (regular > TimeSpan.Zero && work > regular) ot = work - regular;
            }

            return (work, brk, ot);
        }

        private async Task<(DateTime? ruleIn, DateTime? ruleOut)> GetAssignedRuleTimesAsync(Guid userId, DateTime day)
        {
            _logger.LogDebug("PunchLogs: GetAssignedRuleTimes user={UserId} date={Date}", userId, day);
            try
            {
                var rule = await _db.AssignAttendanceRules
                    .Where(a => a.UserId == userId && a.AttendanceRuleId != null)
                    .Select(a => new { In = a.AttendanceRule.InTime, Out = a.AttendanceRule.OutTime })
                    .FirstOrDefaultAsync();

                if (rule is null || rule.In is null || rule.Out is null)
                {
                    _logger.LogWarning("PunchLogs: No attendance rule for user={UserId}", userId);
                    return (null, null);
                }

                return (day.Date + rule.In.Value, day.Date + rule.Out.Value);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PunchLogs: GetAssignedRuleTimes failed user={UserId} date={Date}", userId, day);
                throw;
            }
        }

        // ====================== USER DAILY ======================
        public async Task<Result<DailyLogDto>> GetDailyAsync(Guid userId, DateTime date)
        {
            _logger.LogInformation("PunchLogs: Daily GET user={UserId} date={Date}", userId, date);

            if (userId == Guid.Empty)
            {
                return new Result<DailyLogDto>
                {
                    Success = false,
                    Data = null,
                    Message = "userId is required.",
                    StatusCode = "400"
                };
            }

            try
            {
                var day = date.Date;
                var next = day.AddDays(1);

                var punches = await _db.Punches
                    .Where(p => p.UserId == userId && (
                           p.AttendanceDate == DateOnly.FromDateTime(day) ||                // NEW: pick up no-punch absent day
                           (p.FirstClockInTime >= day && p.FirstClockInTime < next) ||
                           (p.FirstClockOutTime >= day && p.FirstClockOutTime < next) ||
                           (p.SecondClockInTime >= day && p.SecondClockInTime < next) ||
                           (p.SecondClockOutTime >= day && p.SecondClockOutTime < next)
                    ))
                    .OrderBy(p => p.Id)
                    .ToListAsync();

                var (ruleIn, ruleOut) = await GetAssignedRuleTimesAsync(userId, day);

                var resp = new DailyLogDto { Date = day, OrgInTime = ruleIn, OrgOutTime = ruleOut };

                var anomalies = new List<string>();
                TimeSpan aggWork = TimeSpan.Zero, aggBreak = TimeSpan.Zero, aggOT = TimeSpan.Zero;
                string? lastStatus = null;
                string? workStatus = null;

                foreach (var punch in punches)
                {
                    if (punch.InTimeAnomaly) anomalies.Add("Clock In");
                    if (punch.OutTimeAnomaly) anomalies.Add("Clock Out");
                    if (punch.WorkDurationAnomaly) anomalies.Add("Work Duration");

                    if (punch.IsFirstClockedIn && punch.FirstClockInTime.HasValue)
                        resp.CustomPunchLogs.Add(new PunchEventDto { TimeType = "in", Time = punch.FirstClockInTime.Value, Type = "In Time", IpAddress = punch.IpAddress });
                    if (punch.IsFirstClockedOut && punch.FirstClockOutTime.HasValue)
                        resp.CustomPunchLogs.Add(new PunchEventDto { TimeType = "out", Time = punch.FirstClockOutTime.Value, Type = "Out Time", IpAddress = punch.IpAddress });
                    if (punch.IsSecondClockedIn && punch.SecondClockInTime.HasValue)
                        resp.CustomPunchLogs.Add(new PunchEventDto { TimeType = "in", Time = punch.SecondClockInTime.Value, Type = "In Time", IpAddress = punch.IpAddress });
                    if (punch.IsSecondClockedOut && punch.SecondClockOutTime.HasValue)
                        resp.CustomPunchLogs.Add(new PunchEventDto { TimeType = "out", Time = punch.SecondClockOutTime.Value, Type = "Out Time", IpAddress = punch.IpAddress });

                    var (w, b, ot) = ComputeDurations(punch, ruleIn, ruleOut);
                    if (w > aggWork) aggWork = w;
                    if (b > aggBreak) aggBreak = b;
                    if (ot > aggOT) aggOT = ot;

                    lastStatus = punch.Status?.ToString() ?? lastStatus;
                    workStatus = punch.WfhOrWfo.ToString() ?? workStatus;
                }

                resp.AnomalyTypes = anomalies.Distinct().ToList();
                resp.Status = lastStatus;
                resp.WorkDuration = aggWork == TimeSpan.Zero ? "--" : ToHms(aggWork);
                resp.BreakDuration = aggBreak == TimeSpan.Zero ? "--" : ToHms(aggBreak);
                resp.OvertimeDuration = aggOT == TimeSpan.Zero ? "--" : ToHms(aggOT);
                resp.WfhOrWfo = workStatus;

                // ---- Rule fallback when day is Present (or treated as Present) but no punches exist ----
                bool noInOrOut = !resp.CustomPunchLogs.Any();
                bool looksPresent = string.Equals(resp.Status, "P", StringComparison.OrdinalIgnoreCase)
                                    || punches.Any(x => x.IsApproved || x.IsPenaltyReverted); // treat as Present

                if (noInOrOut && looksPresent && ruleIn.HasValue && ruleOut.HasValue)
                {
                    // Synthesize punch events for display
                    resp.CustomPunchLogs.Add(new PunchEventDto { TimeType = "in", Time = ruleIn.Value, Type = "In Time", IpAddress = "system" });
                    resp.CustomPunchLogs.Add(new PunchEventDto { TimeType = "out", Time = ruleOut.Value, Type = "Out Time", IpAddress = "system" });

                    // Compute durations from rule window
                    var workByRule = ruleOut.Value - ruleIn.Value;
                    var brkByRule = TimeSpan.Zero;
                    var otByRule = TimeSpan.Zero;

                    // Fill response durations (do not overwrite if we already computed from real punches)
                    resp.WorkDuration = ToHms(workByRule);
                    resp.BreakDuration = ToHms(brkByRule);
                    resp.OvertimeDuration = ToHms(otByRule);
                }

                if (punches.Any())
                {
                    foreach (var punch in punches)
                    {
                        punch.WorkDuration = aggWork;
                        punch.BreakDuration = aggBreak;
                        punch.Overtime = aggOT;
                    }
                    await _db.SaveChangesAsync();
                }

                _logger.LogInformation("PunchLogs: Daily OK user={UserId} date={Date} events={Count}", userId, date, resp.CustomPunchLogs.Count);

                return new Result<DailyLogDto>
                {
                    Success = true,
                    Data = resp,
                    Message = "Daily log fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PunchLogs: Daily FAIL user={UserId} date={Date}", userId, date);
                return new Result<DailyLogDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching daily log",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<MonthlyLogResponseDto>> GetMonthlyAsync(
    Guid userId, int year, int month, int? page = null, int? pageSize = null)
        {
            _logger.LogInformation("PunchLogs: Monthly GET user={UserId} period={Month}/{Year}", userId, month, year);

            if (userId == Guid.Empty || year <= 0 || month < 1 || month > 12)
            {
                return new Result<MonthlyLogResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "userId, year, and month are required and must be valid.",
                    StatusCode = "400"
                };
            }

            try
            {
                // AttendanceDate is DateOnly — filter with a [start, nextMonth) range
                var startDateOnly = new DateOnly(year, month, 1);
                var nextMonth = startDateOnly.AddMonths(1);

                // Fallback range across actual timestamps (DateTime)
                var startDateTime = new DateTime(year, month, 1, 0, 0, 0);
                var nextMonthDateTime = startDateTime.AddMonths(1);


                IQueryable<Punch> query = _db.Punches.Where(p =>
                    p.UserId == userId &&
                    (
                        // original AttendanceDate window
                        (p.AttendanceDate >= startDateOnly && p.AttendanceDate < nextMonth)
                        ||
                        // fallback: any punch time that lands within the month
                        ((p.FirstClockInTime >= startDateTime && p.FirstClockInTime < nextMonthDateTime) ||
                          (p.FirstClockOutTime >= startDateTime && p.FirstClockOutTime < nextMonthDateTime) ||
                          (p.SecondClockInTime >= startDateTime && p.SecondClockInTime < nextMonthDateTime) ||
                          (p.SecondClockOutTime >= startDateTime && p.SecondClockOutTime < nextMonthDateTime))
                    )
                );

                // Primary sort by AttendanceDate (desc); optional tie-breaker by latest known time
                query = query
                    .OrderByDescending(p => p.AttendanceDate)
                    .ThenByDescending(p => p.SecondClockOutTime ?? p.FirstClockOutTime ?? p.SecondClockInTime ?? p.FirstClockInTime);

                int? total = null;
                if (page.HasValue && pageSize.HasValue && page.Value > 0 && pageSize.Value > 0)
                {
                    total = await query.CountAsync();
                    query = (IOrderedQueryable<Punch>)query
                        .Skip((page.Value - 1) * pageSize.Value)
                        .Take(pageSize.Value);

                    _logger.LogDebug("Monthly pagination: Total={Total}, Page={Page}, Size={Size}", total, page, pageSize);
                }

                var list = await query.ToListAsync();

                // Keep your existing rule lookup (uses DateTime fine)
                var rulesStart = new DateTime(year, month, 1);
                var (ruleIn, ruleOut) = await GetAssignedRuleTimesAsync(userId, rulesStart);

                var items = new List<MonthlyLogItemDto>();
                foreach (var p in list)
                {
                    // Prefer AttendanceDate when present; else, fall back to first available punch time
                    var when = p.AttendanceDate != default
                        ? p.AttendanceDate.ToDateTime(TimeOnly.MinValue)
                        : (p.FirstClockInTime ?? p.FirstClockOutTime ?? p.SecondClockInTime ?? p.SecondClockOutTime
                           ?? startDateTime);

                    var (work, brk, ot) = ComputeDurations(p, ruleIn, ruleOut);

                    bool noTimes = !p.FirstClockInTime.HasValue
                       && !p.FirstClockOutTime.HasValue
                       && !p.SecondClockInTime.HasValue
                       && !p.SecondClockOutTime.HasValue;

                    bool isEffectivelyPresent = (p.Status == PunchStatus.P) || p.IsApproved || p.IsPenaltyReverted;

                    DateTime? effIn = p.FirstClockInTime;
                    DateTime? effOut = p.SecondClockOutTime ?? p.FirstClockOutTime;

                    if (noTimes && isEffectivelyPresent && ruleIn.HasValue && ruleOut.HasValue)
                    {
                        effIn = ruleIn.Value;
                        effOut = ruleOut.Value;

                        work = ruleOut.Value - ruleIn.Value;
                        brk = TimeSpan.Zero;
                        ot = TimeSpan.Zero;
                    }

                    items.Add(new MonthlyLogItemDto
                    {
                        PunchId = p.Id,
                        Date = when.Date,
                        UserId = p.UserId,
                        Status = p.Status?.ToString(),
                        InTime = effIn,                           // was p.FirstClockInTime
                        OutTime = effOut,                         // was p.SecondClockOutTime ?? p.FirstClockOutTime
                        WorkDuration = ToHms(work),
                        BreakDuration = ToHms(brk),
                        OvertimeDuration = ToHms(ot),
                        Breaks = p.BreakCount ?? 0,
                        Outstanding = p.Outstanding,
                        IsApproved = p.IsApproved,
                        IsPenaltyReverted = p.IsPenaltyReverted,
                        IsRequested = p.IsRequested,
                        IsRejected = p.IsRejected,
                        WfhOrWfo = p.WfhOrWfo ?? WfhOrWfo.WorkFromOffice,
                        Location = p.Location
                    });

                    // persist computed fields (unchanged)
                    p.WorkDuration = work;
                    p.BreakDuration = brk;
                    p.Overtime = ot;
                }

                if (list.Count > 0) await _db.SaveChangesAsync();

                _logger.LogInformation("PunchLogs: Monthly OK user={UserId} period={Month}/{Year} count={Count}", userId, month, year, items.Count);

                return new Result<MonthlyLogResponseDto>
                {
                    Success = true,
                    Data = new MonthlyLogResponseDto
                    {
                        Year = year,
                        Month = month,
                        Items = items,
                        Page = page,
                        PageSize = pageSize,
                        Total = total
                    },
                    Message = "Monthly log fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PunchLogs: Monthly FAIL user={UserId} period={Month}/{Year}", userId, month, year);
                return new Result<MonthlyLogResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching monthly log",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }



        private static string BuildFullName(UserResponse u)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(u.FirstName)) parts.Add(u.FirstName);
            if (!string.IsNullOrWhiteSpace(u.MiddleName)) parts.Add(u.MiddleName);
            if (!string.IsNullOrWhiteSpace(u.LastName)) parts.Add(u.LastName);
            return parts.Count > 0 ? string.Join(" ", parts) : "Unknown";
        }


        // ====================== ADMIN DAILY (single or all) ======================
        public async Task<Result<DailyLogsResponseDto>> GetDailyAllAsync(DateTime date)
        {
            _logger.LogInformation("PunchLogs: GetDailyAll (no school filter) date={Date}", date);

            try
            {
                var start = date.Date;
                var end = start.AddDays(1);

                var list = await _db.Punches
                    .Where(p =>
                           (p.FirstClockInTime >= start && p.FirstClockInTime < end) ||
                           (p.FirstClockOutTime >= start && p.FirstClockOutTime < end) ||
                           (p.SecondClockInTime >= start && p.SecondClockInTime < end) ||
                           (p.SecondClockOutTime >= start && p.SecondClockOutTime < end))
                    .OrderByDescending(p =>
                            p.FirstClockInTime ??
                            p.FirstClockOutTime ??
                            p.SecondClockInTime ??
                            p.SecondClockOutTime)
                    .ToListAsync();

                // Distinct users in this day
                var userIds = list.Select(x => x.UserId).Distinct().ToList();

                // Build details via GetUserDetails per user (no school filter in this overload)
                var userDetails = new Dictionary<Guid, (string FullName, string? EmpId, string? Dept, int? WorkLocId)>();
                foreach (var uid in userIds)
                {
                    try
                    {
                        var res = await _userClient.GetAsync<Result<UserResponse>>(
                            $"{ApiConstants.GetUserDetails}/{uid}");
                        if (res?.Success == true && res.Data != null && res.Data.Id.HasValue)
                        {
                            var u = res.Data;
                            userDetails[uid] = (
                                BuildFullName(u),
                                u.employeeId,
                                u.DepartmentName,
                                u.workLocationId
                            );
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "GetUserDetails failed for UserId={UserId}", uid);
                    }
                }

                var items = new List<DailyLogItemDto>();

                foreach (var p in list)
                {
                    var (work, brk, ot) = ComputeDurations(p, null, null);

                    userDetails.TryGetValue(p.UserId, out var u);

                    bool noTimes = !p.FirstClockInTime.HasValue
                       && !p.FirstClockOutTime.HasValue
                       && !p.SecondClockInTime.HasValue
                       && !p.SecondClockOutTime.HasValue;

                    bool isEffectivelyPresent = (p.Status == PunchStatus.P) || p.IsApproved || p.IsPenaltyReverted;

                    DateTime? ruleIn = null, ruleOut = null;
                    if (noTimes && isEffectivelyPresent)
                    {
                        var ruleTimes = await GetAssignedRuleTimesAsync(p.UserId, date.Date);
                        ruleIn = ruleTimes.ruleIn;
                        ruleOut = ruleTimes.ruleOut;
                        if (ruleIn.HasValue && ruleOut.HasValue)
                        {
                            work = ruleOut.Value - ruleIn.Value;
                            brk = TimeSpan.Zero;
                            ot = TimeSpan.Zero;
                        }
                    }

                    items.Add(new DailyLogItemDto
                    {
                        PunchId = p.Id,
                        UserId = p.UserId,
                        UserName = u.FullName ?? "Unknown",
                        EmployeeId = u.EmpId,
                        Department = u.Dept,
                        Location = u.WorkLocId.ToString(),
                        Date = start,
                        Status = p.Status?.ToString(),
                        InTime = noTimes ? ruleIn : p.FirstClockInTime,                  // fallback
                        OutTime = noTimes ? ruleOut : (p.SecondClockOutTime ?? p.FirstClockOutTime),
                        WorkDuration = ToHms(work),
                        BreakDuration = ToHms(brk),
                        OvertimeDuration = ToHms(ot),
                        Breaks = p.BreakCount ?? 0,
                        Outstanding = p.Outstanding,
                        IsApproved = p.IsApproved,
                        IsPenaltyReverted = p.IsPenaltyReverted,
                        IsRequested = p.IsRequested,
                        IsRejected = p.IsRejected,
                        WfhOrWfo = p.WfhOrWfo,
                        
                        Anomaly = (p.Status == PunchStatus.AN || p.Status == PunchStatus.A || p.Status == PunchStatus.AC) ? "1" : "------"
                    });

                    // Persist computed fields
                    p.WorkDuration = work;
                    p.BreakDuration = brk;
                    p.Overtime = ot;
                }

                if (list.Count > 0)
                    await _db.SaveChangesAsync();

                _logger.LogInformation("PunchLogs: GetDailyAll OK date={Date} count={Count}", date, items.Count);

                return new Result<DailyLogsResponseDto>
                {
                    Success = true,
                    Data = new DailyLogsResponseDto { Date = start, Items = items },
                    Message = "Daily logs fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PunchLogs: GetDailyAll FAIL date={Date}", date);
                return new Result<DailyLogsResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching daily logs",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }



        public async Task<Result<MonthlyLogResponseDto>> GetMonthlyAllAsync(
    int year, int month, int? page = null, int? pageSize = null, int? schoolId = null)
        {
            _logger.LogInformation(
                "PunchLogs: MonthlyAll GET schoolId={SchoolId}, raw inputs: year={Year}, month={Month}, page={Page}, pageSize={PageSize}",
                schoolId, year, month, page, pageSize);

            if (year <= 0 || month < 1 || month > 12)
            {
                return new Result<MonthlyLogResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "year and month are required and must be valid.",
                    StatusCode = "400"
                };
            }

            try
            {
                // ===== Range for DateOnly and DateTime =====
                var start = new DateOnly(year, month, 1);
                var nextMonth = start.AddMonths(1);

                var startDt = new DateTime(year, month, 1, 0, 0, 0);
                var nextMonthDt = startDt.AddMonths(1);

                // ===== Base query: keep your AttendanceDate filter AND add timestamp fallback =====
                IQueryable<Punch> query = _db.Punches.Where(p =>
                    (p.AttendanceDate >= start && p.AttendanceDate < nextMonth) ||
                    ((p.FirstClockInTime >= startDt && p.FirstClockInTime < nextMonthDt) ||
                      (p.FirstClockOutTime >= startDt && p.FirstClockOutTime < nextMonthDt) ||
                      (p.SecondClockInTime >= startDt && p.SecondClockInTime < nextMonthDt) ||
                      (p.SecondClockOutTime >= startDt && p.SecondClockOutTime < nextMonthDt))
                );

                // ===== School filter (unchanged) =====
                var userDetails = new Dictionary<Guid, (string FullName, string? EmpId, string? Dept, int? WorkLocId, string? WorkLocName)>();
                if (schoolId.HasValue && schoolId.Value > 0)
                {
                    var allUsersResult = await _userClient.GetAsync<Result<IEnumerable<UserResponse>>>(
                        $"{ApiConstants.GetAllUsers}/{schoolId.Value}"
                    );

                    if (allUsersResult?.Success == true && allUsersResult.Data != null)
                    {
                        var users = allUsersResult.Data.Where(u => u.Id.HasValue).ToList();
                        var schoolUserIds = users.Select(u => u.Id!.Value).ToList();

                        if (schoolUserIds.Count > 0)
                            query = query.Where(p => schoolUserIds.Contains(p.UserId));

                        foreach (var u in users)
                        {
                            var key = u.Id!.Value;
                            if (!userDetails.ContainsKey(key))
                            {
                                userDetails[key] = (
                                    BuildFullName(u),
                                    u.employeeId,
                                    u.DepartmentName,
                                    u.workLocationId,   
                                    u.workLocation      
                                );
                            }
                        }


                        _logger.LogDebug("MonthlyAll: school filter applied: schoolId={SchoolId}, users={Count}",
                            schoolId.Value, schoolUserIds.Count);
                    }
                    else
                    {
                        _logger.LogWarning("MonthlyAll: failed to fetch users for schoolId={SchoolId}; school filter skipped", schoolId.Value);
                    }
                }

                // ===== Sort (unchanged) =====
                query = query
                    .OrderByDescending(p => p.AttendanceDate)
                    .ThenByDescending(p =>
                        p.SecondClockOutTime ?? p.FirstClockOutTime ?? p.SecondClockInTime ?? p.FirstClockInTime);

                // ===== Pagination (unchanged) =====
                int? total = null;
                if (page.HasValue && pageSize.HasValue && page.Value > 0 && pageSize.Value > 0)
                {
                    total = await query.CountAsync();
                    query = (IOrderedQueryable<Punch>)query
                        .Skip((page.Value - 1) * pageSize.Value)
                        .Take(pageSize.Value);

                    _logger.LogDebug("MonthlyAll: pagination applied Total={Total}, Page={Page}, Size={Size}", total, page, pageSize);
                }

                var list = await query.ToListAsync();
                var userIds = list.Select(p => p.UserId).Distinct().ToList();
                var rawFullHours = await _db.AssignAttendanceRules
                    .Where(a => a.UserId.HasValue                      // ✅ guard the nullable
                             && userIds.Contains(a.UserId.Value)       // ✅ compare Guid to Guid
                             && a.AttendanceRuleId != null)
                    .Select(a => new
                    {
                        UserId = a.UserId.Value,                       // ✅ project as non-nullable Guid
                        a.AttendanceRule.FullHours                     // likely int? (hours) — change if minutes
                    })
                    .ToListAsync();


                var fullHoursByUser = rawFullHours
                .GroupBy(x => x.UserId)
                .ToDictionary(
                    g => g.Key,
                    g =>
                    {
                        int? fh = g.Select(x => x.FullHours).FirstOrDefault();
                        return fh.HasValue ? (TimeSpan?)TimeSpan.FromHours(fh.Value) : null;
                    }
                );
                // ===== Enrich missing users (unchanged) =====
                var missingUserIds = list.Select(x => x.UserId)
                                         .Distinct()
                                         .Where(uid => !userDetails.ContainsKey(uid))
                                         .ToList();

                foreach (var uid in missingUserIds)
                {
                    try
                    {
                        var res = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{uid}");
                        if (res?.Success == true && res.Data != null && res.Data.Id.HasValue)
                        {
                            var u = res.Data;
                            userDetails[uid] = (
                                BuildFullName(u),
                                u.employeeId,
                                u.DepartmentName,
                                u.workLocationId,
                                u.workLocation   
                            );
                        }

                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "GetUserDetails failed for UserId={UserId}", uid);
                    }
                }

                // ===== Map to DTOs (only change: WfhOrWfo null-safe + date fallback) =====
                var items = new List<MonthlyLogItemDto>();
                foreach (var p in list)
                {
                    // Prefer AttendanceDate; if it was missing/wrong, fall back to the earliest available punch time
                    var when = p.AttendanceDate != default
                        ? p.AttendanceDate.ToDateTime(TimeOnly.MinValue)
                        : (p.FirstClockInTime ?? p.FirstClockOutTime ?? p.SecondClockInTime ?? p.SecondClockOutTime ?? startDt);

                    var (work, brk, ot) = ComputeDurations(p, null, null);

                    bool noTimes = !p.FirstClockInTime.HasValue
                       && !p.FirstClockOutTime.HasValue
                       && !p.SecondClockInTime.HasValue
                       && !p.SecondClockOutTime.HasValue;

                    bool isEffectivelyPresent = (p.Status == PunchStatus.P) || p.IsApproved || p.IsPenaltyReverted;

                    // we may not have a day-specific rule in/out here; fetch per user/date
                    DateTime? ruleIn = null, ruleOut = null;
                    if (noTimes && isEffectivelyPresent)
                    {
                        var ruleTimes = await GetAssignedRuleTimesAsync(p.UserId, when.Date);
                        ruleIn = ruleTimes.ruleIn;
                        ruleOut = ruleTimes.ruleOut;
                        if (ruleIn.HasValue && ruleOut.HasValue)
                        {
                            work = ruleOut.Value - ruleIn.Value;
                            brk = TimeSpan.Zero;
                            ot = TimeSpan.Zero;
                        }
                    }


                    //if (fullHoursByUser.TryGetValue(p.UserId, out var fhTs) && fhTs.HasValue && work > fhTs.Value)
                    //{
                    //    ot = work - fhTs.Value;
                    //}

                    userDetails.TryGetValue(p.UserId, out var u);

                    items.Add(new MonthlyLogItemDto
                    {
                        PunchId = p.Id,
                        Date = when.Date,
                        Status = p.Status?.ToString(),
                        InTime = noTimes ? ruleIn : p.FirstClockInTime,               
                        OutTime = noTimes ? ruleOut : (p.SecondClockOutTime ?? p.FirstClockOutTime),
                        WorkDuration = ToHms(work),
                        BreakDuration = ToHms(brk),
                        OvertimeDuration = ToHms(ot),
                        Breaks = p.BreakCount ?? 0,
                        Outstanding = p.Outstanding,
                        IsApproved = p.IsApproved,
                        IsPenaltyReverted = p.IsPenaltyReverted,
                        IsRequested = p.IsRequested,
                        IsRejected = p.IsRejected,

                        // ✅ FIX: null-safe enum (no .Value)
                        WfhOrWfo = p.WfhOrWfo ?? WfhOrWfo.WorkFromOffice,

                        // Enrichment
                        UserId = p.UserId,
                        UserName = u.FullName ?? "Unknown",
                        EmployeeId = u.EmpId,
                        Department = u.Dept,
                        Location = !string.IsNullOrWhiteSpace(u.WorkLocName)
                            ? u.WorkLocName
                            : (!string.IsNullOrWhiteSpace(p.Location)
                                ? p.Location
                                : (u.WorkLocId.HasValue ? u.WorkLocId.Value.ToString() : null))
                    });

                    // Persist computed fields (unchanged)
                    p.WorkDuration = work;
                    p.BreakDuration = brk;
                    p.Overtime = ot;
                }

                if (list.Count > 0) await _db.SaveChangesAsync();

                _logger.LogInformation("PunchLogs: MonthlyAll OK period={Month}/{Year} count={Count}", month, year, items.Count);

                return new Result<MonthlyLogResponseDto>
                {
                    Success = true,
                    Data = new MonthlyLogResponseDto
                    {
                        Year = year,
                        Month = month,
                        Items = items,
                        Page = page,
                        PageSize = pageSize,
                        Total = total
                    },
                    Message = "Monthly logs fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PunchLogs: MonthlyAll FAIL period={Month}/{Year}", month, year);
                return new Result<MonthlyLogResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching monthly logs",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        public async Task<Result<ApprovalResponseDto>> GetRequestedAsync(
        Guid? userId, int? schoolId,
        DateTime? startDate = null, DateTime? endDate = null,
        int? page = null, int? pageSize = null)
        {
            _logger.LogInformation(
                "Approvals: Requested (pending) GET userId={UserId}, schoolId={SchoolId}, range={Start}->{End}, page={Page}, size={Size}",
                userId, schoolId, startDate, endDate, page, pageSize);

            try
            {
                // ---- base query: requested but not processed (not approved/reverted), and not rejected
                IQueryable<Punch> query = _db.Punches.Where(p =>
                    p.IsRequested &&
                    !p.IsRejected &&
                    !(p.IsApproved || p.IsPenaltyReverted) // pending only
                );

                // ---- user filter
                if (userId.HasValue && userId.Value != Guid.Empty)
                {
                    query = query.Where(p => p.UserId == userId.Value);
                    _logger.LogDebug("Approvals: user filter applied: {UserId}", userId.Value);
                }

                // ---- school filter (via SMS users)
                List<Guid>? schoolUserIds = null;
                if (schoolId.HasValue && schoolId.Value > 0)
                {
                    var allUsersResult = await _userClient.GetAsync<Result<IEnumerable<UserResponse>>>(
                        $"{ApiConstants.GetAllUsers}/{schoolId.Value}"
                    );

                    if (allUsersResult?.Success == true && allUsersResult.Data != null)
                    {
                        schoolUserIds = allUsersResult.Data.Where(u => u.Id.HasValue).Select(u => u.Id!.Value).ToList();
                        if (schoolUserIds.Count > 0)
                        {
                            query = query.Where(p => schoolUserIds.Contains(p.UserId));
                        }
                        _logger.LogDebug("Approvals: school filter applied: schoolId={SchoolId}, users={Count}",
                            schoolId.Value, schoolUserIds.Count);
                    }
                    else
                    {
                        _logger.LogWarning("Approvals: failed to fetch users for schoolId={SchoolId}; school filter skipped", schoolId.Value);
                    }
                }

                // ---- date range (inclusive) across any punch time
                if (startDate.HasValue && endDate.HasValue)
                {
                    var s = startDate.Value;
                    var e = endDate.Value;
                    query = query.Where(p =>
                        (p.FirstClockInTime >= s && p.FirstClockInTime <= e) ||
                        (p.FirstClockOutTime >= s && p.FirstClockOutTime <= e) ||
                        (p.SecondClockInTime >= s && p.SecondClockInTime <= e) ||
                        (p.SecondClockOutTime >= s && p.SecondClockOutTime <= e)
                    );
                    _logger.LogDebug("Approvals: date range applied: {Start}..{End}", s, e);
                }

                // ---- order newest first (by any time available)
                query = query.OrderByDescending(p =>
                    p.FirstClockInTime ??
                    p.FirstClockOutTime ??
                    p.SecondClockInTime ??
                    p.SecondClockOutTime
                );

                // ---- pagination
                int? total = null;
                if (page.HasValue && pageSize.HasValue && page > 0 && pageSize > 0)
                {
                    total = await query.CountAsync();
                    query = (IOrderedQueryable<Punch>)query
                        .Skip((page.Value - 1) * pageSize.Value)
                        .Take(pageSize.Value);
                    _logger.LogDebug("Approvals: pagination applied Total={Total}, Page={Page}, Size={Size}", total, page, pageSize);
                }

                var list = await query.ToListAsync();
                _logger.LogDebug("Approvals: requested (pending) count={Count}", list.Count);

                // ---- build user lookup (minimal to what we need)
                Dictionary<Guid, (string FullName, string? Department, string? DesignationName, string? ManagerName, string? EmployeeId)> userDetails = new();
                if (userId.HasValue && userId.Value != Guid.Empty)
                {
                    var userResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId.Value}");
                    if (userResult?.Success == true && userResult.Data?.Id.HasValue == true)
                    {
                        var u = userResult.Data;
                        userDetails[u.Id!.Value] = (BuildFullName(u), u.DepartmentName, u.DesignationName, u.ManagerName, u.employeeId);
                    }
                }
                else if (schoolUserIds != null && schoolUserIds.Count > 0)
                {
                    // we already fetched them; rebuild details dict for names
                    var allUsersResult = await _userClient.GetAsync<Result<IEnumerable<UserResponse>>>($"{ApiConstants.GetAllUsers}/{schoolId!.Value}");
                    if (allUsersResult?.Success == true && allUsersResult.Data != null)
                    {
                        userDetails = allUsersResult.Data
                            .Where(u => u.Id.HasValue)
                            .ToDictionary(
                                u => u.Id!.Value,
                                u => (BuildFullName(u), u.DepartmentName, u.DesignationName, u.ManagerName, u.employeeId)
                            );
                    }
                }

                // ---- map items (with linked flags in RESPONSE)
                var items = new List<ApprovalDto>();
                foreach (var p in list)
                {
                    var date = PickDate(p.FirstClockInTime, p.FirstClockOutTime, p.SecondClockInTime, p.SecondClockOutTime) ?? DateTime.Now;
                    var (work, brk, ot) = ComputeDurations(p, null, null);

                    bool rawApproved = p.IsApproved;
                    bool rawReverted = p.IsPenaltyReverted;
                    bool rawRejected = p.IsRejected;

                    bool respApproved = rawRejected ? false : (rawApproved || rawReverted);
                    bool respReverted = rawRejected ? false : (rawApproved || rawReverted);

                    items.Add(new ApprovalDto
                    {
                        PunchId = p.Id,
                        UserId = p.UserId,
                        UserName = userDetails.TryGetValue(p.UserId, out var ud) ? ud.FullName : "Unknown",
                        EmployeeId = userDetails.TryGetValue(p.UserId, out ud) ? ud.EmployeeId : null,
                        Department = userDetails.TryGetValue(p.UserId, out ud) ? ud.Department : null,
                        DesignationName = userDetails.TryGetValue(p.UserId, out ud) ? ud.DesignationName : null,
                        ManagerName = userDetails.TryGetValue(p.UserId, out ud) ? ud.ManagerName : null,
                        Date = date,
                        Status = p.Status?.ToString(),
                        InTime = p.FirstClockInTime,
                        OutTime = p.SecondClockOutTime ?? p.FirstClockOutTime,
                        WorkDuration = ToHms(work),
                        Location = p.Location,
                        BreakDuration = ToHms(brk),
                        OvertimeDuration = ToHms(ot),
                        Breaks = p.BreakCount ?? 0,
                        Outstanding = p.Outstanding,
                        // linked flags in payload
                        IsApproved = respApproved,
                        IsPenaltyReverted = respReverted,
                        IsRequested = p.IsRequested,
                        WfhOrWfo = p.WfhOrWfo,
                        IsRejected = rawRejected,
                        Anomaly = (p.Status == PunchStatus.AN || p.Status == PunchStatus.A || p.Status == PunchStatus.AC) ? "1" : "------"
                    });

                    p.WorkDuration = work;
                    p.BreakDuration = brk;
                    p.Overtime = ot;
                }

                if (list.Count > 0)
                    await _db.SaveChangesAsync();

                _logger.LogInformation("Approvals: requested (pending) OK items={Count}", items.Count);

                return new Result<ApprovalResponseDto>
                {
                    Success = true,
                    Data = new ApprovalResponseDto { Items = items, Page = page, PageSize = pageSize, Total = total },
                    Message = "Requested (pending) approvals fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Approvals: requested (pending) FAIL userId={UserId}, schoolId={SchoolId}", userId, schoolId);
                return new Result<ApprovalResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching requested approvals",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        public async Task<Result<ApprovalResponseDto>> GetRequestedAndApprovedAsync(
    Guid? userId, int? schoolId ,
    DateTime? startDate = null, DateTime? endDate = null,
    int? page = null, int? pageSize = null)
        {
            _logger.LogInformation(
                "Approvals: Requested+Approved GET userId={UserId}, schoolId={SchoolId}, range={Start}->{End}, page={Page}, size={Size}",
                userId, schoolId, startDate, endDate, page, pageSize);

            try
            {
                // ---- base: requested and processed (approved or reverted), not rejected
                IQueryable<Punch> query = _db.Punches.Where(p =>
                    p.IsRequested &&
                    !p.IsRejected &&
                    (p.IsApproved || p.IsPenaltyReverted)
                );

                if (userId.HasValue && userId.Value != Guid.Empty)
                {
                    query = query.Where(p => p.UserId == userId.Value);
                    _logger.LogDebug("Approvals: user filter applied: {UserId}", userId.Value);
                }

                // ---- school filter via SMS users
                List<Guid>? schoolUserIds = null;
                if (schoolId.HasValue && schoolId.Value > 0)
                {
                    var allUsersResult = await _userClient.GetAsync<Result<IEnumerable<UserResponse>>>(
                        $"{ApiConstants.GetAllUsers}/{schoolId.Value}"
                    );

                    if (allUsersResult?.Success == true && allUsersResult.Data != null)
                    {
                        schoolUserIds = allUsersResult.Data.Where(u => u.Id.HasValue).Select(u => u.Id!.Value).ToList();
                        if (schoolUserIds.Count > 0)
                        {
                            query = query.Where(p => schoolUserIds.Contains(p.UserId));
                        }
                        _logger.LogDebug("Approvals: school filter applied: schoolId={SchoolId}, users={Count}",
                            schoolId.Value, schoolUserIds.Count);
                    }
                    else
                    {
                        _logger.LogWarning("Approvals: failed to fetch users for schoolId={SchoolId}; school filter skipped", schoolId.Value);
                    }
                }

                // ---- date range (inclusive)
                if (startDate.HasValue && endDate.HasValue)
                {
                    var s = startDate.Value;
                    var e = endDate.Value;
                    query = query.Where(p =>
                        (p.FirstClockInTime >= s && p.FirstClockInTime <= e) ||
                        (p.FirstClockOutTime >= s && p.FirstClockOutTime <= e) ||
                        (p.SecondClockInTime >= s && p.SecondClockInTime <= e) ||
                        (p.SecondClockOutTime >= s && p.SecondClockOutTime <= e)
                    );
                    _logger.LogDebug("Approvals: date range applied: {Start}..{End}", s, e);
                }

                // ---- ordering
                query = query.OrderByDescending(p =>
                    p.FirstClockInTime ??
                    p.FirstClockOutTime ??
                    p.SecondClockInTime ??
                    p.SecondClockOutTime
                );

                // ---- pagination
                int? total = null;
                if (page.HasValue && pageSize.HasValue && page > 0 && pageSize > 0)
                {
                    total = await query.CountAsync();
                    query = (IOrderedQueryable<Punch>)query
                        .Skip((page.Value - 1) * pageSize.Value)
                        .Take(pageSize.Value);
                    _logger.LogDebug("Approvals: pagination applied Total={Total}, Page={Page}, Size={Size}", total, page, pageSize);
                }

                var list = await query.ToListAsync();
                _logger.LogDebug("Approvals: requested+approved count={Count}", list.Count);

                // ---- user lookup
                Dictionary<Guid, (string FullName, string? Department, string? DesignationName, string? ManagerName, string? EmployeeId)> userDetails = new();
                if (userId.HasValue && userId.Value != Guid.Empty)
                {
                    var userResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId.Value}");
                    if (userResult?.Success == true && userResult.Data?.Id.HasValue == true)
                    {
                        var u = userResult.Data;
                        userDetails[u.Id!.Value] = (BuildFullName(u), u.DepartmentName, u.DesignationName, u.ManagerName, u.employeeId);
                    }
                }
                else if (schoolUserIds != null && schoolUserIds.Count > 0)
                {
                    var allUsersResult = await _userClient.GetAsync<Result<IEnumerable<UserResponse>>>($"{ApiConstants.GetAllUsers}/{schoolId!.Value}");
                    if (allUsersResult?.Success == true && allUsersResult.Data != null)
                    {
                        userDetails = allUsersResult.Data
                            .Where(u => u.Id.HasValue)
                            .ToDictionary(
                                u => u.Id!.Value,
                                u => (BuildFullName(u), u.DepartmentName, u.DesignationName, u.ManagerName, u.employeeId)
                            );
                    }
                }

                // ---- map with linked flags in payload
                var items = new List<ApprovalDto>();
                foreach (var p in list)
                {
                    var date = PickDate(p.FirstClockInTime, p.FirstClockOutTime, p.SecondClockInTime, p.SecondClockOutTime) ?? DateTime.Now;
                    var (work, brk, ot) = ComputeDurations(p, null, null);

                    bool rawApproved = p.IsApproved;
                    bool rawReverted = p.IsPenaltyReverted;
                    bool rawRejected = p.IsRejected;

                    bool respApproved = rawRejected ? false : (rawApproved || rawReverted);
                    bool respReverted = rawRejected ? false : (rawApproved || rawReverted);

                    items.Add(new ApprovalDto
                    {
                        PunchId = p.Id,
                        UserId = p.UserId,
                        UserName = userDetails.TryGetValue(p.UserId, out var ud) ? ud.FullName : "Unknown",
                        EmployeeId = userDetails.TryGetValue(p.UserId, out ud) ? ud.EmployeeId : null,
                        Department = userDetails.TryGetValue(p.UserId, out ud) ? ud.Department : null,
                        DesignationName = userDetails.TryGetValue(p.UserId, out ud) ? ud.DesignationName : null,
                        ManagerName = userDetails.TryGetValue(p.UserId, out ud) ? ud.ManagerName : null,
                        Date = date,
                        Status = p.Status?.ToString(),
                        InTime = p.FirstClockInTime,
                        OutTime = p.SecondClockOutTime ?? p.FirstClockOutTime,
                        WorkDuration = ToHms(work),
                        Location = p.Location,
                        BreakDuration = ToHms(brk),
                        OvertimeDuration = ToHms(ot),
                        Breaks = p.BreakCount ?? 0,
                        Outstanding = p.Outstanding,
                        // linked flags in payload
                        IsApproved = respApproved,
                        IsPenaltyReverted = respReverted,
                        IsRequested = p.IsRequested,
                        WfhOrWfo = p.WfhOrWfo,
                        IsRejected = rawRejected,
                        Anomaly = (p.Status == PunchStatus.AN || p.Status == PunchStatus.A || p.Status == PunchStatus.AC) ? "1" : "------"
                    });

                    p.WorkDuration = work;
                    p.BreakDuration = brk;
                    p.Overtime = ot;
                }

                if (list.Count > 0)
                    await _db.SaveChangesAsync();

                _logger.LogInformation("Approvals: requested+approved OK items={Count}", items.Count);

                return new Result<ApprovalResponseDto>
                {
                    Success = true,
                    Data = new ApprovalResponseDto { Items = items, Page = page, PageSize = pageSize, Total = total },
                    Message = "Requested & approved approvals fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Approvals: requested+approved FAIL userId={UserId}, schoolId={SchoolId}", userId, schoolId);
                return new Result<ApprovalResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching requested & approved approvals",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }
        public async Task<(byte[] bytes, string contentType, string fileName)>
            ExportMonthlyAllAsync(int year, int month, int? schoolId, CancellationToken ct = default)
        {
            _logger.LogInformation("PunchLogs: ExportMonthlyAll year={Year} month={Month} schoolId={SchoolId}",
                year, month, schoolId);

            if (year <= 0 || month < 1 || month > 12)
                throw new ArgumentException("year and month are required and must be valid.");

            // Reuse your existing repository call; passing null page/pageSize returns ALL rows
            var res = await GetMonthlyAllAsync(year, month, null, null, schoolId);
            var items = (res?.Data?.Items) ?? new List<MonthlyLogItemDto>();

            // --- local helpers (kept simple and compiler-friendly) ---
            string Csv(string input)
            {
                if (string.IsNullOrEmpty(input)) return "";
                var needsQuotes = input.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0;
                if (!needsQuotes) return input;
                return $"\"{input.Replace("\"", "\"\"")}\"";
            }

            string FmtDateOnly(DateTime d) =>
                d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            string FmtDateTime(DateTime? d) =>
                d.HasValue ? d.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : "";

            string Str(object o)
            {
                if (o == null) return "";

                // common primitives
                if (o is bool b) return b ? "true" : "false";
                if (o is int i) return i.ToString(CultureInfo.InvariantCulture);
                if (o is long l) return l.ToString(CultureInfo.InvariantCulture);
                if (o is double d) return d.ToString(CultureInfo.InvariantCulture);
                if (o is float f) return f.ToString(CultureInfo.InvariantCulture);
                if (o is decimal m) return m.ToString(CultureInfo.InvariantCulture);
                if (o is Guid g) return g.ToString();
                if (o is DateTime dt) return dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                if (o is string s) return s;

                // enums (nullable enums with value arrive as the underlying enum type when boxed)
                var t = o.GetType();
                if (t.IsEnum) return o.ToString() ?? "";
                var underlying = Nullable.GetUnderlyingType(t);
                if (underlying != null && underlying.IsEnum) return o.ToString() ?? "";

                // fallback
                return o.ToString() ?? "";
            }

            // --- build CSV (UTF-8 BOM so Excel opens cleanly) ---
            var sb = new StringBuilder();

            sb.AppendLine(string.Join(",", new[]
            {
                "PunchId","Date","Status","InTime","OutTime","WorkDuration","BreakDuration","OvertimeDuration",
                "Breaks","Outstanding","IsApproved","IsPenaltyReverted","IsRequested","IsRejected","WfhOrWfo",
                "UserId","UserName","EmployeeId","Department","Location"
            }));

            foreach (var r in items)
            {
                var line = new[]
                {
                    Csv(r.PunchId.ToString()),
                    Csv(FmtDateOnly(r.Date)),
                    Csv(r.Status ?? ""),

                    Csv(FmtDateTime(r.InTime)),
                    Csv(FmtDateTime(r.OutTime)),

                    Csv(r.WorkDuration ?? ""),
                    Csv(r.BreakDuration ?? ""),
                    Csv(r.OvertimeDuration ?? ""),

                    Csv(Str(r.Breaks)),
                    Csv(Str(r.Outstanding)),         // works for bool or bool?
                    Csv(Str(r.IsApproved)),          // works for bool or bool?
                    Csv(Str(r.IsPenaltyReverted)),   // works for bool or bool?
                    Csv(Str(r.IsRequested)),         // works for bool or bool?
                    Csv(Str(r.IsRejected)),          // works for bool or bool?
                    Csv(Str(r.WfhOrWfo)),            // works for enum or nullable enum

                    Csv(r.UserId.ToString()),
                    Csv(r.UserName ?? ""),
                    Csv(r.EmployeeId ?? ""),
                    Csv(r.Department ?? ""),
                    Csv(r.Location ?? "")
                };

                sb.AppendLine(string.Join(",", line));
            }

            var preamble = Encoding.UTF8.GetPreamble();
            var body = Encoding.UTF8.GetBytes(sb.ToString());
            var merged = new byte[preamble.Length + body.Length];
            Buffer.BlockCopy(preamble, 0, merged, 0, preamble.Length);
            Buffer.BlockCopy(body, 0, merged, preamble.Length, body.Length);

            var fileName = $"MonthlyLogs_{year:D4}-{month:D2}.csv";
            return (merged, "text/csv", fileName);
        }
    }
}

