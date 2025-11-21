using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.PunchDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using iText.Commons.Actions.Contexts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Org.BouncyCastle.Ocsp;
using SMSystem.Entity.ModelDTO.PunchDTO;

using SMSystem.Services.Interfaces;
using SMSystem.Services.Repository;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace SMSystem.Services.Repository
{
    public class PunchService : IPunchService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<PunchService> _logger;
        private readonly IGenericUserClientRepository _userClient;
        private readonly IAttendanceRuleRepository _attendanceRuleRepo;

        public sealed record BackfillResult(
    DateTime ForDateLocal,
    int TotalEligibleUsers,
    int AlreadyHadPunch,
    int markedHoliday,
    int markedWeeklyOff,
    int MarkedAbsent, 
    int markedFullLeave,
    int markedHalfLeave,
    int markedAbsent,
    int SkippedByCalendarOrLeave);
        public PunchService(ApplicationDbContext context, ILogger<PunchService> logger, IGenericUserClientRepository userClient, IAttendanceRuleRepository attendanceRuleRepo)
        {
            _context = context;
            _logger = logger;
            _userClient = userClient;
            _attendanceRuleRepo = attendanceRuleRepo;

        }


        // Get effective rates for a school (latest rule)
        private async Task<(decimal absentRate, decimal anomalyRate)> GetRatesAsync(int schoolId, CancellationToken ct = default)
        {
            var rule = await _context.AttendanceRules
                .AsNoTracking()
                .Where(r => r.SchoolId == schoolId)
                .OrderByDescending(r => r.Id)
                .FirstOrDefaultAsync(ct);

            var absent = rule?.AbsentDeductionPerAbsent ?? 0m; // required in your model
            var anomaly = (rule?.EnableAnomalyTracking ?? false) ? (rule?.AnomalyDeductionPerAnomaly ?? 0m) : 0m;
            return (absent, anomaly);
        }

        // Add/subtract LopDays in PayrollAttendance for the punch's month
        private async Task AdjustPayrollLopForPunchAsync(Punch punch, decimal delta, CancellationToken ct = default)
        {
            if (delta == 0m) return;
            if (punch.SchoolId is null) return; // need school id to read rates consistently

            // Attribute to month of the attendance day (fallback to FirstClockInTime)
            var when = punch.FirstClockInTime?.Date ?? punch.AttendanceDate.ToDateTime(new TimeOnly(0, 0)).Date;
            var year = when.Year;
            var month = when.Month;

            var pa = await _context.PayrollAttendances
                .FirstOrDefaultAsync(a => a.UserId == punch.UserId && a.Year == year && a.Month == month, ct);

            if (pa == null)
            {
                pa = new PayrollAttendance
                {
                    UserId = punch.UserId,
                    Year = year,
                    Month = month,
                    AbsentDays = 0,
                    OutstandingAnomalies = 0,
                    LopDays = delta,      // start with delta
                    AbsentDates = string.Empty,
                    CreatedAt = DateTime.UtcNow
                };
                _context.PayrollAttendances.Add(pa);
            }
            else
            {
                pa.LopDays += delta;     // accumulate
                pa.UpdatedAt = DateTime.UtcNow;
                _context.PayrollAttendances.Update(pa);
            }

            await _context.SaveChangesAsync(ct);
        }



        // ===== Geo helpers & DTOs (PRIVATE) =====

        private static readonly TimeZoneInfo IST = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

        private static DateTime EnsureUtc(DateTime dt)
        {
            if (dt.Kind == DateTimeKind.Utc) return dt;
            if (dt.Kind == DateTimeKind.Local) return dt.ToUniversalTime();
            return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }

        private static DateTime ToIst(DateTime utc)
        {
            return TimeZoneInfo.ConvertTimeFromUtc(EnsureUtc(utc), IST);
        }

        private static double ToRad(double deg) => Math.PI * deg / 180.0;
        private static double HaversineMeters(double lat1, double lon1, double lat2, double lon2)
        {
            const double R = 6371000.0; 
            var dLat = ToRad(lat2 - lat1);
            var dLon = ToRad(lon2 - lon1);
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                    Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2)) *
                    Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            var c = 2 * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
            return R * c;
        }

        private sealed class HomeFenceResponse { public double? HomeLat { get; set; } public double? HomeLon { get; set; } public double? HomeRadius { get; set; } }
        private sealed class BranchFenceResponse { public double? Lat { get; set; } public double? Lon { get; set; } public double? Radius { get; set; } }

        // PunchService.cs (inside class)

        private async Task<int?> GetUserSchoolIdAsync(Guid userId)
        {
            try
            {
                var userRes = await _userClient.GetAsync<HRMS.Services.Common.Behaviors.Result<HRMS.Entity.DTO.UserDTO.UserResponse>>
                    ($"{HRMS.Services.Common.Constant.ApiConstants.GetUserDetails}/{userId}");

                if (userRes?.Success == true && userRes.Data != null)
                    return userRes.Data.SchoolId; // assumes UserResponse exposes SchoolId (int?)
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unable to resolve SchoolId for user {UserId}", userId);
            }
            return null;
        }

        
        private async Task<WorkWeek?> GetAssignedWorkWeekForUserAsync(Guid userId, DateTime date, CancellationToken ct)
        {
            // Picks the most recent assignment whose EffectiveFrom <= date
            var ww = await _context.AssignWorkWeeks
                .Include(a => a.WorkWeekRule)
                .Where(a => a.UserId == userId && a.EffectiveFrom <= date)
                .OrderByDescending(a => a.EffectiveFrom)
                .Select(a => a.WorkWeekRule)
                .FirstOrDefaultAsync(ct);

            return ww; 
        }


        // 2) Map a calendar date to the WorkWeek 5×7 cell (1..5 weeks × 1..7 days)
        private WorkDayType GetWorkDayType(WorkWeek rule, DateTime date)
        {
            // Week-of-month: 1..5 (1st week = days 1-7, 2nd = 8-14, etc.)
            var week = ((date.Day - 1) / 7) + 1;
            if (week < 1) week = 1;
            if (week > 5) week = 5; 

            var dow = date.DayOfWeek switch
            {
                DayOfWeek.Monday => 1,
                DayOfWeek.Tuesday => 2,
                DayOfWeek.Wednesday => 3,
                DayOfWeek.Thursday => 4,
                DayOfWeek.Friday => 5,
                DayOfWeek.Saturday => 6,
                DayOfWeek.Sunday => 7,
                _ => 1
            };

            return rule.GetCell(week, dow); 
        }


        // Strict: only return a rule when the user actually has an active assignment for "today"
        private async Task<AttendanceRule?> GetEffectiveAttendanceRuleOrFailAsync(Guid userId, CancellationToken ct)
        {
            var today = DateTime.UtcNow.Date;

            // If your model names differ, adjust below to your actual entities/props:
            // - AssignAttendanceRule (or AssignRule) that links UserId -> RuleId (+ EffectiveDate, EndDate?, IsActive)
            // - AttendanceRule is the actual rule entity to apply for punching
            var rule = await _context.AssignAttendanceRules
                .AsNoTracking()
                .Where(a => a.UserId == userId )
                .Where(a => a.EffectiveDate <= today)
                .OrderByDescending(a => a.EffectiveDate)
                .Select(a => a.AttendanceRule)
                .FirstOrDefaultAsync(ct);

            return rule; 
        }


        private (TimeSpan? AllowedInLatest, TimeSpan? AllowedOutLatest) GetAllowedWindows(AttendanceRule rule)
        {
            // Allowed windows are InTime+InGrace and OutTime+OutGrace (both optional)
            var allowedIn = (rule.InTime?.Add(rule.InGracePeriod ?? TimeSpan.Zero));
            var allowedOut = (rule.OutTime?.Add(rule.OutGracePeriod ?? TimeSpan.Zero));
            return (allowedIn, allowedOut);
        }

        private async Task<DateTime?> GetLastAttendanceDateAsync(Guid userId, CancellationToken ct)
        {
            var lastPunch = await _context.Punches
                .AsNoTracking()
                .Where(p => p.UserId == userId && p.FirstClockInTime.HasValue)
                .OrderByDescending(p => p.FirstClockInTime)
                .Select(p => p.FirstClockInTime!.Value.Date)
                .FirstOrDefaultAsync(ct);

            // If default(DateTime) was returned, there was no record
            return lastPunch == default ? (DateTime?)null : lastPunch;
        }


        private async Task ReconcileMissingDaysAsync(Guid userId, DateTime todayLocal, CancellationToken ct)
        {
            // Start from the day after the last attendance date; if none, do nothing
            var lastDate = await GetLastAttendanceDateAsync(userId, ct);
            var start = (lastDate?.AddDays(1)) ?? (DateTime?)null;
            var end = todayLocal.Date.AddDays(-1);
            if (start == null || start > end) return;

            for (var d = start.Value.Date; d <= end; d = d.AddDays(1))
            {
                // Skip if any punch already exists for that date (defensive)
                var exists = await _context.Punches
                    .AnyAsync(p => p.UserId == userId
                                && p.FirstClockInTime.HasValue
                                && p.FirstClockInTime.Value.Date == d, ct);
                if (exists) continue;

                // WorkWeek/Leave/Holiday derive the status
                var status = PunchStatus.P; // will be overridden

                // WorkWeek
                var ww = await GetAssignedWorkWeekForUserAsync(userId, d, ct);
                if (ww != null)
                {
                    var cell = GetWorkDayType(ww, d); // Off / Half / Work
                    if (cell == WorkDayType.Off)
                    {
                        status = PunchStatus.WO;
                    }
                    else if (cell == WorkDayType.Half)
                    {
                        status = PunchStatus.HL; // baseline; no times → stays HL
                    }
                }

                // Holidays override WorkWeek (institution-wide)
                var isHoliday = await IsPublicHolidayAsync(d);
                if (isHoliday)
                {
                    status = PunchStatus.H;
                }

                // Approved leave overrides WorkWeek/Holiday where applicable
                var leave = await _context.StaffLeave.FirstOrDefaultAsync(l =>
                        l.UserId == userId &&
                        l.StrtDate!.Value.Date <= d &&
                        l.EndDate!.Value.Date >= d &&
                        l.Status == "Approved", ct);

                if (leave != null)
                {
                    // Full-day leave
                    if (leave.SelectHalf1 == StaffLeave.SelectHalf.FirstHalf &&
                        leave.SelectHalf2 == StaffLeave.SelectHalf.SecondHalf)
                    {
                        status = PunchStatus.L;
                    }
                    else
                    {
                        // Same-half indicates half-day leave
                        if ((leave.SelectHalf1 == StaffLeave.SelectHalf.FirstHalf &&
                             leave.SelectHalf2 == StaffLeave.SelectHalf.FirstHalf) ||
                            (leave.SelectHalf1 == StaffLeave.SelectHalf.SecondHalf &&
                             leave.SelectHalf2 == StaffLeave.SelectHalf.SecondHalf))
                        {
                            status = PunchStatus.HL;
                        }
                    }
                }

                // If none of the above marked the day as WO/H/L/HL, treat as Absent (working day)
                if (status == PunchStatus.P) status = PunchStatus.A;

                var punch = new Punch
                {
                    UserId = userId,
                    // No times => a pure “status row”
                    FirstClockInTime = null,
                    FirstClockOutTime = null,
                    SecondClockInTime = null,
                    SecondClockOutTime = null,
                    WfhOrWfo = WfhOrWfo.WorkFromOffice, // neutral default; not used by consumer for A/WO/H/L
                    IpAddress = "0.0.0.0",
                    Status = status
                };

                // Keep your counters consistent
                UpdatePunchCounts(punch);       // will remain 0/0
                UpdateTimeCalculations(punch);  // will remain zero durations

                _context.Punches.Add(punch);
            }

            await _context.SaveChangesAsync(ct);
        }


        private async Task<bool> HasEffectiveAttendanceRuleAsync(Guid userId, CancellationToken ct)
        {
            var today = DateTime.UtcNow.Date;

            // NOTE: No Include on scalar FKs. This is fast and safe.
            return await _context.AssignAttendanceRules
                .AsNoTracking()
                .AnyAsync(a =>
                    a.UserId == userId &&
                    a.EffectiveDate <= today,
                    ct);
        }

        private async Task EnsureAttendanceRuleOrThrowAsync(Guid userId, CancellationToken ct)
        {
            const string oneLineMsg =
                "Clock action blocked: no Attendance Rule is assigned to this user. Please contact your administrator.";

            try
            {
                if (!await HasEffectiveAttendanceRuleAsync(userId, ct))
                {
                    _logger.LogWarning("{Msg} UserId={UserId}", oneLineMsg, userId);
                    throw new InvalidOperationException(oneLineMsg);
                }
            }
            catch (InvalidOperationException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Attendance rule check failed for UserId={UserId}", userId);
                throw new InvalidOperationException(oneLineMsg);
            }
        }

        private async Task<bool> HasHalfDayApprovedLeaveForPunchAsync(Punch punch)
        {
            // Figure out the calendar date for this punch
            var date = punch.AttendanceDate != default
                ? punch.AttendanceDate.ToDateTime(new TimeOnly(0, 0)).Date
                : punch.FirstClockInTime?.Date
                  ?? punch.FirstClockOutTime?.Date
                  ?? ToIst(DateTime.UtcNow).Date;

            // Look for an approved leave covering this date
            var leave = await _context.StaffLeave.FirstOrDefaultAsync(l =>
                l.UserId == punch.UserId &&
                l.StrtDate!.Value.Date <= date &&
                l.EndDate!.Value.Date >= date &&
                l.Status == "Approved");

            if (leave == null)
                return false;

            // Same-half ⇒ half-day leave (HL), just like your other code
            var isHalfDay =
                (leave.SelectHalf1 == StaffLeave.SelectHalf.FirstHalf &&
                 leave.SelectHalf2 == StaffLeave.SelectHalf.FirstHalf) ||
                (leave.SelectHalf1 == StaffLeave.SelectHalf.SecondHalf &&
                 leave.SelectHalf2 == StaffLeave.SelectHalf.SecondHalf);

            return isHalfDay;
        }

        private async Task<(double lat, double lon, double radius, string source)> GetFenceAsync( Guid userId, WfhOrWfo wfhOrWfo, CancellationToken ct)
            {
                if (wfhOrWfo == WfhOrWfo.WorkFromHome)
                {
                    var fence = await _context.EmployeeGeoFences
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x => x.UserId == userId, ct);

                    if (fence == null ||
                        !fence.HomeLat.HasValue || !fence.HomeLon.HasValue ||
                        !fence.HomeRadius.HasValue || fence.HomeRadius.Value <= 0)
                    {
                        throw new InvalidOperationException("Home location or radius not set. Kindly contact HR.");
                    }

                    return (fence.HomeLat.Value, fence.HomeLon.Value, fence.HomeRadius.Value, "WFH");
                }
                else
                {
                    var branch = await (
                        from a in _context.EmployeeBranchAssignments.AsNoTracking()
                        join b in _context.CompanyBranchLocations.AsNoTracking()
                            on a.BranchLocationId equals b.Id
                        where a.UserId == userId && b.Active
                        select b
                    ).FirstOrDefaultAsync(ct);

                    if (branch == null ||
                        !branch.Lat.HasValue || !branch.Lon.HasValue ||
                        !branch.Radius.HasValue || branch.Radius.Value <= 0)
                    {
                        throw new InvalidOperationException("Branch location not assigned or radius not set. Kindly contact HR.");
                    }

                    return (branch.Lat.Value, branch.Lon.Value, branch.Radius.Value, "WFO");
                }
            }


        public async Task<(bool Allowed, string Message)> VerifyGeoFenceAsync(Guid userId, WfhOrWfo wfhOrWfo, double lat, double lon, CancellationToken ct = default)
        {
            try
            {
                var (fLat, fLon, radius, src) = await GetFenceAsync(userId, wfhOrWfo, ct);
                var distance = HaversineMeters(lat, lon, fLat, fLon);

                _logger.LogInformation("GeoFence check user={UserId} src={Src} dist={Dist:0.00}m radius={Radius:0.00}m",
                    userId, src, distance, radius);

                return distance <= radius
                    ? (true, "OK")
                    : (false, "You are outside the allowed Location Radius");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "GeoFence lookup failed for user {UserId}", userId);
                // Surface a friendly message to the client (controller will translate to 400)
                return (false, ex.Message);
            }
        }


        private async Task<Punch?> GetTodayPunchAsync(Guid userId, DateTime nowUtc, CancellationToken ct)
        {
            var d = nowUtc.Date;
            return await _context.Punches
                .OrderByDescending(p => p.Id)
                .FirstOrDefaultAsync(p => p.UserId == userId
                                       && p.FirstClockInTime.HasValue
                                       && p.FirstClockInTime.Value.Date == d, ct);
        }

        // --- Safe time helpers (SQL TIME cannot be negative or >= 24h) ---
        private static DateTime AsUtc(DateTime dt)
        {
            return dt.Kind == DateTimeKind.Utc
                ? dt
                : dt.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(dt, DateTimeKind.Utc)
                    : dt.ToUniversalTime();
        }

        private static TimeSpan ClampToSqlTime(TimeSpan span)
        {
            if (span < TimeSpan.Zero) span = TimeSpan.Zero;
            // 23:59:59.9999999 max for SQL TIME
            var max = new TimeSpan(23, 59, 59) + TimeSpan.FromTicks(9_999_999);
            if (span > max) span = max;
            return span;
        }

        private static TimeSpan SafeDuration(DateTime? start, DateTime? end)
        {
            if (!start.HasValue || !end.HasValue) return TimeSpan.Zero;
            var s = AsUtc(start.Value);
            var e = AsUtc(end.Value);
            return ClampToSqlTime(e - s);
        }

        public async Task<PunchResponseDto> GeoClockInAsync(GeoPunchRequestDto dto, string clientIpAddress, CancellationToken ct = default)
        {
            // 1) Validate user (SMS)
            var userValidation = await ValidateUserWithDetailsAsync(dto.UserId);
            if (!userValidation.IsValid)
                throw new ArgumentException(userValidation.ErrorMessage);

            // 2) Ensure WfhOrWfo is not null before geo-fence check
            if (!dto.WfhOrWfo.HasValue)
                throw new ArgumentException("Work location type (WFH/WFO) must be specified.");

            // 2) Geo-fence check (WFO/WFH)
            var verificationResult = await VerifyGeoFenceAsync(dto.UserId, dto.WfhOrWfo.Value, dto.Latitude, dto.Longitude, ct);
            if (!verificationResult.Allowed)
                throw new InvalidOperationException(verificationResult.Message);

            // 3) Must have an effective AttendanceRule assigned (block if missing)
            await EnsureAttendanceRuleOrThrowAsync(dto.UserId, ct);

            // 3.5) NEW: backfill missing days up to yesterday
            var nowLocal = ToIst(DateTime.UtcNow);
            try
            {
                await ReconcileMissingDaysAsync(dto.UserId, nowLocal, ct);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("workweek rule not assigned", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Skipping backfill for user {UserId}: {Message}", dto.UserId, ex.Message);
            }

            // 5) Fetch today's punch …
            var existing = await GetTodayPunchAsync(dto.UserId, nowLocal, ct);

            // 6) First clock-in of the day
            if (existing == null)
            {
                var createDto = new CreatePunchDTO
                {
                    UserId = dto.UserId,
                    FirstClockInTime = nowLocal,
                    WfhOrWfo = dto.WfhOrWfo.Value
                };

                // Status (P / AN, etc.) should be computed inside CreateAsync using DeterminePunchStatus + rule
                return await CreateAsync(createDto, clientIpAddress);
            }

            // 7) Second clock-in (after a valid first in/out and no second in yet)
            if (existing.FirstClockInTime.HasValue &&
                existing.FirstClockOutTime.HasValue &&
                !existing.SecondClockInTime.HasValue)
            {
                var upd = new PunchRequestDto
                {
                    UserId = dto.UserId,
                    SecondClockInTime = nowLocal,
                    WfhOrWfo = dto.WfhOrWfo.Value
                };

                return await UpdateAsync(existing.Id, upd, clientIpAddress);
            }

            throw new InvalidOperationException("You have already clocked in and not clocked out yet.");
        }

        public async Task<PunchResponseDto> GeoClockOutAsync(GeoPunchRequestDto dto, string clientIpAddress, CancellationToken ct = default)
        {
            // 1) Validate user (SMS)
            var userValidation = await ValidateUserWithDetailsAsync(dto.UserId);
            if (!userValidation.IsValid)
                throw new ArgumentException(userValidation.ErrorMessage);

            // 2) Ensure WfhOrWfo is not null before geo-fence check
            if (!dto.WfhOrWfo.HasValue)
                throw new ArgumentException("Work location type (WFH/WFO) must be specified.");

            // 2) Geo-fence check (WFO/WFH)
            var (allowed, msg) = await VerifyGeoFenceAsync(dto.UserId, dto.WfhOrWfo.Value, dto.Latitude, dto.Longitude, ct);
            if (!allowed)
                throw new InvalidOperationException(msg);

            // 3) Must have an effective AttendanceRule assigned (block if missing)
            await EnsureAttendanceRuleOrThrowAsync(dto.UserId, ct);

            // 4) Find today's active punch
            var nowLocal = ToIst(DateTime.UtcNow);
            var punch = await GetTodayPunchAsync(dto.UserId, nowLocal, ct);
            if (punch == null || !punch.FirstClockInTime.HasValue)
                throw new InvalidOperationException("No active clock-in found for today.");

            // 5) Location-type must match (WFO/WFH)
            if (punch.WfhOrWfo != dto.WfhOrWfo)
                throw new InvalidOperationException("Clock-out must be at the same location type as clock-in.");

            // 6) Build update payload
            var upd = new PunchRequestDto
            {
                UserId = dto.UserId,
                WfhOrWfo = dto.WfhOrWfo.Value
            };

            if (!punch.FirstClockOutTime.HasValue)
            {
                upd.FirstClockOutTime = nowLocal;
            }
            else if (punch.SecondClockInTime.HasValue && !punch.SecondClockOutTime.HasValue)
            {
                upd.SecondClockOutTime = nowLocal;
            }
            else
            {
                throw new InvalidOperationException("You have already clocked out for today.");
            }

            // 7) Persist & let UpdateAsync/DeterminePunchStatus apply rule logic (OutTime+OutGrace, durations, etc.)
            return await UpdateAsync(punch.Id, upd, clientIpAddress);
        }

        public async Task<PunchResponseDto> GeoSecondClockInAsync(GeoPunchRequestDto dto, string clientIpAddress, CancellationToken ct = default)
        {
            // 1) User validation (SMS)
            var userValidation = await ValidateUserWithDetailsAsync(dto.UserId);
            if (!userValidation.IsValid)
                throw new ArgumentException(userValidation.ErrorMessage);
            if (!dto.WfhOrWfo.HasValue)
                throw new ArgumentException("Work location type (WFH/WFO) must be specified.");
            // 2) Geo-fence check (WFH/WFO)
            var (allowed, msg) = await VerifyGeoFenceAsync(dto.UserId, dto.WfhOrWfo.Value, dto.Latitude, dto.Longitude, ct);
            if (!allowed)
                throw new InvalidOperationException(msg);

            // 3) Must have an effective AttendanceRule assigned
            var rule = await GetEffectiveAttendanceRuleOrFailAsync(dto.UserId, ct);
            if (rule == null)
                throw new InvalidOperationException("No attendance rule is assigned to this user. Please contact your administrator.");

            // 4) Must have finished first session and not yet started second
            var nowLocal = ToIst(DateTime.UtcNow);
            var punch = await GetTodayPunchAsync(dto.UserId, nowLocal, ct);
            if (punch == null || !punch.FirstClockInTime.HasValue)
                throw new InvalidOperationException("No active clock-in found for today.");

            if (!punch.FirstClockOutTime.HasValue)
                throw new InvalidOperationException("First session must be clocked out before starting the second session.");

            if (punch.SecondClockInTime.HasValue)
                throw new InvalidOperationException("You have already clocked in for the second session.");

            // 5) Update only the second clock-in on the same record
            var upd = new PunchRequestDto
            {
                UserId = dto.UserId,
                SecondClockInTime = nowLocal,
                WfhOrWfo = dto.WfhOrWfo.Value 
            };

            return await UpdateAsync(punch.Id, upd, clientIpAddress);
        }

        public async Task<PunchResponseDto> GeoSecondClockOutAsync(GeoPunchRequestDto dto, string clientIpAddress, CancellationToken ct = default)
        {
            // 1) User validation (SMS)
            var userValidation = await ValidateUserWithDetailsAsync(dto.UserId);
            if (!userValidation.IsValid)
                throw new ArgumentException(userValidation.ErrorMessage);
            if (!dto.WfhOrWfo.HasValue)
                throw new ArgumentException("Work location type (WFH/WFO) must be specified.");
            // 2) Geo-fence check (WFH/WFO)
            var (allowed, msg) = await VerifyGeoFenceAsync(dto.UserId, dto.WfhOrWfo.Value, dto.Latitude, dto.Longitude, ct);
            if (!allowed)
                throw new InvalidOperationException(msg);

            // 3) Must have an effective AttendanceRule assigned
            var rule = await GetEffectiveAttendanceRuleOrFailAsync(dto.UserId, ct);
            if (rule == null)
                throw new InvalidOperationException("No attendance rule is assigned to this user. Please contact your administrator.");

            // 4) Must have a second clock-in and no second clock-out yet
            var nowLocal = ToIst(DateTime.UtcNow);
            var punch = await GetTodayPunchAsync(dto.UserId, nowLocal, ct);
            if (punch == null || !punch.SecondClockInTime.HasValue)
                throw new InvalidOperationException("No second session clock-in found for today.");

            if (punch.SecondClockOutTime.HasValue)
                throw new InvalidOperationException("You have already clocked out for the second session.");

            // 5) Enforce “same location type as second clock-in”
            if (punch.WfhOrWfo != dto.WfhOrWfo)
                throw new InvalidOperationException("Clock-out must be at the same location type as the second session clock-in.");

            // 6) Update only the second clock-out
            var upd = new PunchRequestDto
            {
                UserId = dto.UserId,
                SecondClockOutTime = nowLocal,
                WfhOrWfo = dto.WfhOrWfo.Value
            };

            // Status/grace/duration handling remains in UpdateAsync/DeterminePunchStatus
            return await UpdateAsync(punch.Id, upd, clientIpAddress);
        }

        public async Task<MonthlyPunchReportDto> GetAllByUserForMonthAsync( Guid userId, int? year, int? month, CancellationToken ct = default)
        {
            var nowLocal = ToIst(DateTime.UtcNow);
            var y = year ?? nowLocal.Year;
            var m = month ?? nowLocal.Month;

            // Window: 1st .. min(last day, today)
            var periodStart = new DateTime(y, m, 1);
            var periodEnd = new DateTime(y, m, DateTime.DaysInMonth(y, m));
            var today = nowLocal.Date;
            if (periodEnd > today) periodEnd = today;

            // Respect DateOfJoin from SMS
            var userRes = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
            if (userRes?.Success != true || userRes.Data == null)
                throw new InvalidOperationException("Unable to read user info for report.");

            var doj = userRes.Data.DateOfJoin?.Date;
            if (doj.HasValue && doj.Value > periodStart) periodStart = doj.Value;
            if (periodStart > periodEnd)
            {
                return new MonthlyPunchReportDto
                {
                    UserId = userId,
                    Year = y,
                    Month = m,
                    PeriodStart = periodStart,
                    PeriodEnd = periodEnd,
                    Days = new List<MonthlyPunchDayDto>()
                };
            }

            // Pull punches in window
            var punches = await _context.Punches.AsNoTracking()
                .Where(p => p.UserId == userId
                            && p.FirstClockInTime.HasValue
                            && p.FirstClockInTime.Value.Date >= periodStart
                            && p.FirstClockInTime.Value.Date <= periodEnd)
                .ToListAsync(ct);

            var byDate = punches
                .GroupBy(p => p.FirstClockInTime!.Value.Date)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First());

            var days = new List<MonthlyPunchDayDto>();
            for (var d = periodStart; d <= periodEnd; d = d.AddDays(1))
            {
                if (byDate.TryGetValue(d, out var p))
                {
                    days.Add(new MonthlyPunchDayDto
                    {
                        Date = d,
                        Status = p.Status ?? PunchStatus.P,
                        FirstClockInTime = p.FirstClockInTime,
                        FirstClockOutTime = p.FirstClockOutTime,
                        SecondClockInTime = p.SecondClockInTime,
                        SecondClockOutTime = p.SecondClockOutTime,
                        PunchInCount = p.PunchInCount,
                        PunchOutCount = p.PunchOutCount,
                        IpAddress = p.IpAddress,
                        WfhOrWfo = p.WfhOrWfo
                    });
                }
                else
                {
                    // No punch → derive from WorkWeek/Holiday/Leave
                    var status = await ComputeNoActivityStatusAsync(userId, d, ct);
                    days.Add(new MonthlyPunchDayDto { Date = d, Status = status });
                }
            }

            // Totals
            var report = new MonthlyPunchReportDto
            {
                UserId = userId,
                Year = y,
                Month = m,
                PeriodStart = periodStart,
                PeriodEnd = periodEnd,
                Days = days
            };

            report.Present = days.Count(x => x.Status == PunchStatus.P);
            report.Absent = days.Count(x => x.Status == PunchStatus.A);
            report.Anomaly = days.Count(x => x.Status == PunchStatus.AN || x.Status == PunchStatus.AC);
            report.WeeklyOff = days.Count(x => x.Status == PunchStatus.WO);
            report.Holiday = days.Count(x => x.Status == PunchStatus.H);
            report.LeaveFull = days.Count(x => x.Status == PunchStatus.L);
            report.LeaveHalf = days.Count(x => x.Status == PunchStatus.HL);

            return report;
        }

        private async Task<WorkWeek?> GetLatestSchoolWorkWeekForUserAsync(Guid userId, CancellationToken ct)
        {
            try
            {
                var user = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                var schoolId = user?.Success == true ? user.Data?.SchoolId : null;
                if (schoolId is null) return null;

                return await _context.WorkWeeks
                    .AsNoTracking()
                    .Where(w => w.SchoolId == schoolId.Value)
                    .OrderByDescending(w => w.Id)
                    .FirstOrDefaultAsync(ct);
            }
            catch
            {
                return null;
            }
        }

        private async Task<PunchStatus> ComputeNoActivityStatusAsync(Guid userId, DateTime date, CancellationToken ct)
        {
            // Holidays override everything
            if (await IsPublicHolidayAsync(date)) return PunchStatus.H;

            // Approved leave (full/half)
            var leave = await _context.StaffLeave.FirstOrDefaultAsync(l =>
                l.UserId == userId &&
                l.StrtDate!.Value.Date <= date &&
                l.EndDate!.Value.Date >= date &&
                l.Status == "Approved", ct);

            if (leave != null)
            {
                if (leave.SelectHalf1 == StaffLeave.SelectHalf.FirstHalf &&
                    leave.SelectHalf2 == StaffLeave.SelectHalf.SecondHalf)
                    return PunchStatus.L;

                if ((leave.SelectHalf1 == StaffLeave.SelectHalf.FirstHalf && leave.SelectHalf2 == StaffLeave.SelectHalf.FirstHalf) ||
                    (leave.SelectHalf1 == StaffLeave.SelectHalf.SecondHalf && leave.SelectHalf2 == StaffLeave.SelectHalf.SecondHalf))
                    return PunchStatus.HL;
            }

            // WorkWeek ⇒ Off → WO, Half → HL, else working day
            var ww = await GetAssignedWorkWeekForUserAsync(userId, date, ct);
            if (ww == null)
            {
                throw new InvalidOperationException("the workweek rule not assigned to the user");
            }
            var cell = GetWorkDayType(ww, date);
            if (cell == WorkDayType.Off) return PunchStatus.WO;

            return PunchStatus.A;
        }



        private async Task<(bool IsValid, string ErrorMessage)> ValidateUserExistsAsync(Guid userId)
        {
            _logger.LogDebug("Validating user existence for UserId: {UserId}", userId);

            try
            {
                // Check if user exists in SMS system
                var existsResult = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{userId}");
                
                if (existsResult?.Success == true && existsResult.Data)
                {
                    _logger.LogDebug("User validation successful for UserId: {UserId}", userId);
                    return (true, string.Empty);
                }



                _logger.LogWarning("User validation failed - user not found in SMS system. UserId: {UserId}", userId);
                return (false, $"User with ID '{userId}' does not exist in the system. Please verify the user ID and ensure the user is registered.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating user existence for UserId: {UserId}", userId);
                return (false, $"Unable to validate user '{userId}' due to system error. Please try again later or contact support.");
            }
        }

        public async Task<(bool IsValid, string ErrorMessage)> ValidatePunchEligibilityAsync(Guid userId, DateTime? punchDate = null)
        {
            _logger.LogDebug("Validating punch eligibility for UserId: {UserId}", userId);

            try
            {
                // Step 1: Quick user existence check
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.IsValid)
                {
                    return userValidation;
                }

                // Step 2: Check for duplicate punch if date is provided
                if (punchDate.HasValue)
                {
                    var duplicateCheck = await CheckForDuplicatePunchAsync(userId, punchDate.Value);
                    if (duplicateCheck.HasDuplicate)
                    {
                        return (false, duplicateCheck.ErrorMessage);
                    }
                }

                _logger.LogDebug("Punch eligibility validation successful for UserId: {UserId}", userId);
                return (true, string.Empty);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating punch eligibility for UserId: {UserId}", userId);
                return (false, $"Unable to validate punch eligibility for user '{userId}'. Please try again later or contact support.");
            }
        }

        private async Task<(bool IsValid, string ErrorMessage, UserResponse? UserData)> ValidateUserWithDetailsAsync(Guid userId)
        {
            _logger.LogDebug("Validating user with details for UserId: {UserId}", userId);

            try
            {
                // Get user details from SMS system
                var userResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                
                if (userResult?.Success == true && userResult.Data != null && userResult.Data.Id.HasValue)
                {
                    var user = userResult.Data;
                    
                    // Additional validation checks
                    if (user.Status != UserStatus.Active)
                    {
                        _logger.LogWarning("User validation failed - user is not active. UserId: {UserId}, Status: {Status}", userId, user.Status);
                        return (false, $"User '{userId}' is not active and cannot perform punch operations.", null);
                    }

                    _logger.LogDebug("User validation with details successful for UserId: {UserId}, Name: {FirstName} {LastName}", 
                        userId, user.FirstName, user.LastName);
                    return (true, string.Empty, user);
                }

                _logger.LogWarning("User validation with details failed - user not found or invalid. UserId: {UserId}", userId);
                return (false, $"User with ID '{userId}' does not exist or is invalid in the system.", null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating user details for UserId: {UserId}", userId);
                return (false, $"Unable to validate user '{userId}' due to system error. Please try again later or contact support.", null);
            }
        }

        private async Task<(bool HasDuplicate, string ErrorMessage)> CheckForDuplicatePunchAsync(Guid userId, DateTime punchDate)
        {
            _logger.LogDebug("Checking for duplicate punch for UserId: {UserId} on date: {PunchDate}", userId, punchDate.Date);

            try
            {
                var existingPunch = await _context.Punches
                    .FirstOrDefaultAsync(p => p.UserId == userId
                                           && p.FirstClockInTime.HasValue
                                           && p.FirstClockInTime.Value.Date == punchDate.Date);

                if (existingPunch != null)
                {
                    _logger.LogWarning("Duplicate punch detected for UserId: {UserId} on date: {PunchDate}, existing PunchId: {ExistingPunchId}", 
                        userId, punchDate.Date, existingPunch.Id);
                    return (true, $"User already has a punch record for {punchDate:yyyy-MM-dd}. Multiple punch records for the same date are not allowed.");
                }

                _logger.LogDebug("No duplicate punch found for UserId: {UserId} on date: {PunchDate}", userId, punchDate.Date);
                return (false, string.Empty);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking for duplicate punch for UserId: {UserId} on date: {PunchDate}", userId, punchDate.Date);
                return (true, "Unable to verify duplicate punch records. Please try again later.");
            }
        }

        private void UpdatePunchCounts(Punch punch)
        {
            _logger.LogDebug("Calculating punch counts for punch {PunchId}", punch.Id);

            var punchInCount = 0;
            var punchOutCount = 0;

            if (punch.FirstClockInTime.HasValue)
            {
                punchInCount++;
                punch.IsFirstClockedIn = true;
                _logger.LogDebug("First clock-in recorded for punch {PunchId}", punch.Id);
            }

            if (punch.SecondClockInTime.HasValue)
            {
                punchInCount++;
                punch.IsSecondClockedIn = true;
                _logger.LogDebug("Second clock-in recorded for punch {PunchId}", punch.Id);
            }

            if (punch.FirstClockOutTime.HasValue)
            {
                punchOutCount++;
                punch.IsFirstClockedOut = true;
                _logger.LogDebug("First clock-out recorded for punch {PunchId}", punch.Id);
            }

            if (punch.SecondClockOutTime.HasValue)
            {
                punchOutCount++;
                punch.IsSecondClockedOut = true;
                _logger.LogDebug("Second clock-out recorded for punch {PunchId}", punch.Id);
            }

            punch.PunchInCount = punchInCount;
            punch.PunchOutCount = punchOutCount;

            // Determine last punch type (1 = punch-in, 2 = punch-out)
            if (punch.SecondClockOutTime.HasValue)
                punch.LastPunchType = 2; // Last action was punch-out
            else if (punch.SecondClockInTime.HasValue)
                punch.LastPunchType = 1; // Last action was punch-in
            else if (punch.FirstClockOutTime.HasValue)
                punch.LastPunchType = 2; // Last action was punch-out
            else if (punch.FirstClockInTime.HasValue)
                punch.LastPunchType = 1; // Last action was punch-in

            _logger.LogInformation("Updated punch counts for punch {PunchId}: PunchInCount={PunchInCount}, PunchOutCount={PunchOutCount}, LastPunchType={LastPunchType}", 
                punch.Id, punch.PunchInCount, punch.PunchOutCount, punch.LastPunchType);
        }

        private void UpdateTimeCalculations(Punch punch)
        {
            // Example — adapt to your actual fields
            var firstSession = SafeDuration(punch.FirstClockInTime, punch.FirstClockOutTime);
            var secondSession = SafeDuration(punch.SecondClockInTime, punch.SecondClockOutTime);

            // If you track break time as "gap between first out and second in":
            var breakSpan = SafeDuration(punch.FirstClockOutTime, punch.SecondClockInTime);

            var total = firstSession + secondSession;
            total = ClampToSqlTime(total);
            breakSpan = ClampToSqlTime(breakSpan);
            
            punch.BreakDuration = breakSpan;    
            punch.WorkDuration = total;
        }




        //OLD Punch Functions
        public async Task<PunchResponseDto> CreateAsync(CreatePunchDTO dto, string clientIpAddress, CancellationToken ct = default)
        {
            await EnsureAttendanceRuleOrThrowAsync(dto.UserId, ct);

            _logger.LogInformation("Creating punch for user {UserId} at {FirstClockInTime} from IP {IpAddress}",
                dto.UserId, dto.FirstClockInTime, clientIpAddress);

            try
            {
                // ========== 1. VALIDATE USER EXISTS ==========
                var userValidation = await ValidateUserWithDetailsAsync(dto.UserId);
                if (!userValidation.IsValid)
                {
                    _logger.LogWarning("Punch creation failed - user validation error for UserId: {UserId}. Error: {Error}",
                        dto.UserId, userValidation.ErrorMessage);
                    throw new ArgumentException(userValidation.ErrorMessage, nameof(dto.UserId));
                }

                var userData = userValidation.UserData!;
                _logger.LogInformation("User validation successful for punch creation. UserId: {UserId}, Name: {FirstName} {LastName}",
                    dto.UserId, userData.FirstName, userData.LastName);

                // ========== 2. CHECK FOR DUPLICATE PUNCH ==========
                var nowIst = ToIst(DateTime.UtcNow);

                // ========== 2. CHECK FOR DUPLICATE PUNCH ==========
                var punchDate = dto.FirstClockInTime?.Date ?? nowIst.Date;
                var duplicateCheck = await CheckForDuplicatePunchAsync(dto.UserId, punchDate);
                if (duplicateCheck.HasDuplicate)
                {
                    _logger.LogWarning("Punch creation failed - duplicate punch detected for UserId: {UserId} on date: {PunchDate}",
                        dto.UserId, punchDate);
                    throw new InvalidOperationException(duplicateCheck.ErrorMessage);
                }

                // ========== 3. CREATE PUNCH RECORD ==========
                var punch = new Punch
                {
                    UserId = dto.UserId,
                    FirstClockInTime = dto.FirstClockInTime ?? nowIst,
                    IpAddress = clientIpAddress,
                    WfhOrWfo = dto.WfhOrWfo,

                    // persist SchoolId from validated user data
                    SchoolId = userData.SchoolId,
                    AttendanceDate = DateOnly.FromDateTime(punchDate)
                };

                // Update punch counts and time calculations
                UpdatePunchCounts(punch);
                UpdateTimeCalculations(punch);

                // ========== 4. GET ATTENDANCE RULE ==========
                var rule = await GetEffectiveAttendanceRuleOrFailAsync(dto.UserId, CancellationToken.None);
                if (rule == null)
                {
                    var msg = "Clock-in blocked: no Attendance Rule is assigned to this user. Please contact your administrator.";
                    _logger.LogWarning("{Message} UserId={UserId}", msg, dto.UserId);
                    throw new InvalidOperationException(msg);
                }

                _logger.LogDebug("Using attendance rule {RuleId} for punch creation. UserId: {UserId}", rule.Id, dto.UserId);

                // ========== 5. DETERMINE PUNCH STATUS ==========
                var punchResult = await DeterminePunchStatus(punch, rule, false);

                punch.Status = punchResult.Status;
                punch.InTimeAnomaly = punchResult.InTimeAnomaly;
                punch.OutTimeAnomaly = punchResult.OutTimeAnomaly;
                punch.WorkDurationAnomaly = punchResult.WorkDurationAnomaly;
                punch.Outstanding =punchResult.Outstanding;

                // ========== 6. SAVE TO DATABASE ==========
                _context.Punches.Add(punch);
                await _context.SaveChangesAsync();

                _logger.LogInformation(
                    "Successfully created punch with ID {PunchId} for user {UserId} ({FirstName} {LastName}) with auto-determined status {Status}, SchoolId={SchoolId}, PunchInCount={PunchInCount}, PunchOutCount={PunchOutCount}",
                    punch.Id, dto.UserId, userData.FirstName, userData.LastName, punch.Status, punch.SchoolId, punch.PunchInCount, punch.PunchOutCount);

                // ========== 7. CREATE PENALTY LOGS IF NEEDED ==========
                await CreatePenaltyLogIfNeededAsync(punch);

                return await GetByIdAsync(punch.Id);
            }
            catch (ArgumentException)
            {
                // Re-throw validation exceptions with original message
                throw;
            }
            catch (InvalidOperationException)
            {
                // Re-throw business logic exceptions with original message
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating punch for user {UserId}", dto.UserId);
                throw new InvalidOperationException($"Failed to create punch record for user '{dto.UserId}'. Please try again later or contact support.", ex);
            }
        }

        public async Task<PunchResponseDto> UpdateAsync(int id, PunchRequestDto dto, string clientIpAddress, CancellationToken ct = default)
        {
            await EnsureAttendanceRuleOrThrowAsync(dto.UserId, ct);

            _logger.LogInformation("Updating punch with ID {PunchId} for user {UserId} from IP {IpAddress}",
                id, dto.UserId, clientIpAddress);

            try
            {
                // ========== 1. VALIDATE PUNCH EXISTS ==========
                var punch = await _context.Punches.FindAsync(id);
                if (punch == null)
                {
                    _logger.LogWarning("Punch update failed - punch with ID {PunchId} not found", id);
                    return null;
                }

                // ========== 2. VALIDATE USER EXISTS ==========
                var userValidation = await ValidateUserWithDetailsAsync(dto.UserId);
                if (!userValidation.IsValid)
                {
                    _logger.LogWarning("Punch update failed - user validation error for UserId: {UserId}. Error: {Error}",
                        dto.UserId, userValidation.ErrorMessage);
                    throw new ArgumentException(userValidation.ErrorMessage, nameof(dto.UserId));
                }

                var userData = userValidation.UserData!;
                _logger.LogInformation("User validation successful for punch update. UserId: {UserId}, Name: {FirstName} {LastName}",
                    dto.UserId, userData.FirstName, userData.LastName);

                // ========== 3. VALIDATE USER OWNERSHIP ==========
                if (punch.UserId != dto.UserId)
                {
                    _logger.LogWarning("Punch update failed - user ID mismatch. PunchUserId: {PunchUserId}, RequestUserId: {RequestUserId}",
                        punch.UserId, dto.UserId);
                    throw new UnauthorizedAccessException($"User '{dto.UserId}' is not authorized to update this punch record.");
                }

                // Store previous counts for comparison
                var previousPunchInCount = punch.PunchInCount;
                var previousPunchOutCount = punch.PunchOutCount;

                // ========== 4. UPDATE PUNCH TIMES ==========
                // inside UpdateAsync(int id, PunchRequestDto dto, ...)
                if (dto.FirstClockInTime.HasValue) punch.FirstClockInTime = dto.FirstClockInTime;
                if (dto.FirstClockOutTime.HasValue) punch.FirstClockOutTime = dto.FirstClockOutTime;
                if (dto.SecondClockInTime.HasValue) punch.SecondClockInTime = dto.SecondClockInTime;
                if (dto.SecondClockOutTime.HasValue) punch.SecondClockOutTime = dto.SecondClockOutTime;
                if (dto.SchoolId.HasValue) punch.SchoolId = dto.SchoolId;

                //punch.SchoolId = userData.SchoolId;
                punch.IpAddress = clientIpAddress;
                punch.WfhOrWfo = dto.WfhOrWfo;
                punch.Outstanding = dto.Outstanding;
                UpdatePunchCounts(punch);
                UpdateTimeCalculations(punch);

                if (punch.PunchInCount != previousPunchInCount || punch.PunchOutCount != previousPunchOutCount)
                {
                    _logger.LogInformation("Punch counts updated for punch {PunchId}: PunchInCount {OldIn}->{NewIn}, PunchOutCount {OldOut}->{NewOut}",
                        id, previousPunchInCount, punch.PunchInCount, previousPunchOutCount, punch.PunchOutCount);
                }

                // ========== 5. GET ATTENDANCE RULE ==========
                var rule = await GetEffectiveAttendanceRuleOrFailAsync(dto.UserId, CancellationToken.None);
                if (rule == null)
                {
                    var msg = "Clock action blocked: no Attendance Rule is assigned to this user. Please contact your administrator.";
                    _logger.LogWarning("{Message} UserId={UserId}", msg, dto.UserId);
                    throw new InvalidOperationException(msg);
                }


                _logger.LogDebug("Using attendance rule {RuleId} for punch update. UserId: {UserId}", rule.Id, dto.UserId);

                // ========== 6. RE-DETERMINE PUNCH STATUS ==========
                var punchResult = await DeterminePunchStatus(punch, rule, true);

                punch.Status = punchResult.Status;
                punch.InTimeAnomaly = punchResult.InTimeAnomaly;
                punch.OutTimeAnomaly = punchResult.OutTimeAnomaly;
                punch.WorkDurationAnomaly = punchResult.WorkDurationAnomaly;

                // ========== 7. SAVE TO DATABASE ==========
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully updated punch with ID {PunchId} for user {UserId} ({FirstName} {LastName}) with auto-determined status {Status}, PunchInCount={PunchInCount}, PunchOutCount={PunchOutCount}",
                    id, dto.UserId, userData.FirstName, userData.LastName, punch.Status, punch.PunchInCount, punch.PunchOutCount);

                // ========== 8. UPDATE PENALTY LOGS IF NEEDED ==========
                await UpdatePenaltyLogIfNeededAsync(punch);

                return await GetByIdAsync(punch.Id);
            }
            catch (ArgumentException)
            {
                // Re-throw validation exceptions with original message
                throw;
            }
            catch (UnauthorizedAccessException)
            {
                
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating punch with ID {PunchId} for user {UserId}", id, dto.UserId);
                throw new InvalidOperationException($"Failed to update punch record for user '{dto.UserId}'. Please try again later or contact support.", ex);
            }
        }

        private async Task<PunchResultDto> DeterminePunchStatus(Punch punch, AttendanceRule rule, bool isUpdate = false)
        {
            _logger.LogDebug("Determining punch status for user {UserId} with punch ID {PunchId}. IsUpdate: {IsUpdate}",
                punch.UserId, punch.Id, isUpdate);

            try
            {
                //var clockInDate = punch.FirstClockInTime?.Date ??
                //  punch.AttendanceDate.ToDateTime(new TimeOnly(0, 0)).Date;
                var clockInDate = punch.FirstClockInTime?.Date ??
                   (punch.AttendanceDate != default
                       ? punch.AttendanceDate.ToDateTime(new TimeOnly(0, 0)).Date
                       : ToIst(DateTime.UtcNow).Date);

                var result = new PunchResultDto
                {
                    Status = PunchStatus.P,
                    InTimeAnomaly = false,
                    OutTimeAnomaly = false,
                    WorkDurationAnomaly = false
                };

                bool hasAnyPunch =
                    punch.FirstClockInTime.HasValue ||
                    punch.FirstClockOutTime.HasValue ||
                    punch.SecondClockInTime.HasValue ||
                    punch.SecondClockOutTime.HasValue;

                

                // 2) WORKWEEK RULE (required for day type)
                var ww = await GetAssignedWorkWeekForUserAsync(punch.UserId, clockInDate, CancellationToken.None);
                if (ww == null)
                    throw new InvalidOperationException("the workweek rule not assigned to the user");

                var cell = GetWorkDayType(ww, clockInDate);

                // If Off day and user worked → treat as P
                if (cell == WorkDayType.Off && hasAnyPunch) { result.Status = PunchStatus.P; return result; }

                // 3) HOLIDAY
                if (await IsPublicHolidayAsync(clockInDate)) { result.Status = PunchStatus.H; return result; }

                // 4) NO CLOCK-IN ⇒ Absent (only now, after we ruled out leave/holiday/off)
                if (!hasAnyPunch)
                {
                    result.Status = PunchStatus.A;
                    return result;
                }

                // 5) IN-TIME anomaly
                var clockInTime = punch.FirstClockInTime!.Value.TimeOfDay;
                if (rule.InTime.HasValue && rule.InGracePeriod.HasValue)
                {
                    var allowedClockIn = rule.InTime.Value + rule.InGracePeriod.Value;
                    if (clockInTime > allowedClockIn)
                    {
                        result.Status = PunchStatus.AN;
                        result.InTimeAnomaly = true;
                        result.Outstanding = 1;
                    }
                }

                // 6) WORK DURATION anomaly
                if (punch.FirstClockOutTime.HasValue || punch.SecondClockOutTime.HasValue)
                {
                    var work = punch.WorkDuration ?? TimeSpan.Zero;
                    if (rule.FullHours.HasValue || rule.FullMinutes.HasValue)
                    {
                        var required = TimeSpan.FromHours(rule.FullHours ?? 0) + TimeSpan.FromMinutes(rule.FullMinutes ?? 0);
                        if (work < required)
                        {
                            var halfThreshold = TimeSpan.FromTicks(required.Ticks / 2);
                            if (cell == WorkDayType.Half && result.Status != PunchStatus.AN)
                                result.Status = PunchStatus.AN;
                            else if (result.Status != PunchStatus.AN)
                                result.Status = work >= halfThreshold ? PunchStatus.AN : PunchStatus.AN;

                            result.WorkDurationAnomaly = true;
                        }
                    }
                }

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error determining punch status for user {UserId}", punch.UserId);
                throw;
            }
        }

        private async Task<bool> IsPublicHolidayAsync(DateTime date)
        {
            return false;
        }

        private async Task<AttendanceRule?> GetUserAttendanceRuleAsync(Guid userId)
        {
            try
            {
                var assignedRule = await _context.AssignAttendanceRules
                    .Include(aar => aar.AttendanceRule)
                    .Where(aar => aar.UserId == userId)
                    .OrderByDescending(aar => aar.EffectiveDate)
                    .FirstOrDefaultAsync();

                return assignedRule?.AttendanceRule;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error getting assigned attendance rule for user {UserId}, falling back to default", userId);
                return null;
            }
        }

        // Helper method to create penalty logs when needed
        private async Task CreatePenaltyLogIfNeededAsync(Punch punch)
        {
            if (punch.Status != PunchStatus.P &&
                punch.Status != PunchStatus.L &&
                punch.Status != PunchStatus.WO &&
                punch.Status != PunchStatus.H &&
                punch.Status != PunchStatus.HL)
            {
                _logger.LogInformation("Creating penalty log for punch {PunchId} with status {Status}", punch.Id, punch.Status);

                var penaltyLog = new PenaltyLog
                {
                    UserId = punch.UserId,
                    PunchId = punch.Id,
                    AnomalyType = GetAnomalyTypeDescription(punch.Status),
                    LeaveType = "Loss of Pay",
                    Month = DateTime.UtcNow.ToString("MMMM yyyy"),
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                switch (punch.Status)
                {
                    case PunchStatus.AN:
                    
                        penaltyLog.PenaltyType = "Half Day";
                        penaltyLog.Deduction = "0.5";
                        break;
                    case PunchStatus.A:
                        penaltyLog.PenaltyType = "Full Day";
                        penaltyLog.Deduction = "1";
                        break;
                    //default:
                    //    penaltyLog.PenaltyType = "Quarter Day";
                    //    penaltyLog.Deduction = "0.25";
                    //    break;
                }

                _context.PenaltyLogs.Add(penaltyLog);
                await _context.SaveChangesAsync();

                if (punch.SchoolId is int sid)
                {
                    var (absentRate, anomalyRate) = await GetRatesAsync(sid);
                    decimal delta = 0m;

                    if (punch.Status == PunchStatus.A) delta = absentRate;
                    if (punch.Status == PunchStatus.AN) delta = anomalyRate;

                    if (delta != 0m)
                        await AdjustPayrollLopForPunchAsync(punch, delta);
                }


                _logger.LogInformation("Created penalty log for punch {PunchId} with penalty type {PenaltyType}", 
                    punch.Id, penaltyLog.PenaltyType);
            }
        }

        // Helper method to update penalty logs when punch is updated
        private async Task UpdatePenaltyLogIfNeededAsync(Punch punch)
        {
            var existingPenaltyLog = await _context.PenaltyLogs
                .FirstOrDefaultAsync(pl => pl.PunchId == punch.Id);

            if(punch.Status == PunchStatus.P || punch.Status == PunchStatus.L ||
                punch.Status == PunchStatus.WO || punch.Status == PunchStatus.H ||
                punch.Status == PunchStatus.HL)
{
                if (existingPenaltyLog != null)
                {
                    // figure out what to subtract: prior log was for A or AN
                    if (punch.SchoolId is int sid)
                    {
                        var (absentRate, anomalyRate) = await GetRatesAsync(sid);

                        decimal delta = 0m;
                        // if the old log was "Full Day" (we wrote that for Absent) subtract Absent rate
                        if (string.Equals(existingPenaltyLog.PenaltyType, "Full Day", StringComparison.OrdinalIgnoreCase))
                            delta = -absentRate;

                        // if the old log was "Half Day" (we wrote that for Anomaly) subtract Anomaly rate
                        if (string.Equals(existingPenaltyLog.PenaltyType, "Half Day", StringComparison.OrdinalIgnoreCase))
                            delta = -anomalyRate;

                        if (delta != 0m)
                            await AdjustPayrollLopForPunchAsync(punch, delta);
                    }

                    _context.PenaltyLogs.Remove(existingPenaltyLog);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Removed penalty log for punch {PunchId} due to status improvement", punch.Id);
                }
                return; 
            }

            else
            {
                if (existingPenaltyLog != null)
                {
                    existingPenaltyLog.AnomalyType = GetAnomalyTypeDescription(punch.Status);
                    existingPenaltyLog.UpdatedAt = DateTime.UtcNow;

                    switch (punch.Status)
                    {
                        case PunchStatus.AN:
                       
                            existingPenaltyLog.PenaltyType = "Half Day";
                            existingPenaltyLog.Deduction = "0.5";
                            break;
                        case PunchStatus.A:
                            existingPenaltyLog.PenaltyType = "Full Day";
                            existingPenaltyLog.Deduction = "1";
                            break;
                    }

                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Updated penalty log for punch {PunchId}", punch.Id);
                }
                else
                {
                    await CreatePenaltyLogIfNeededAsync(punch);
                }
            }
        }

        // Helper method to get anomaly type description
        private string GetAnomalyTypeDescription(PunchStatus? status)
        {
            return status switch
            {
                PunchStatus.AN => "Time Anomaly",
                PunchStatus.AC => "Auto Clock-out",
                PunchStatus.A => "Absent",
                _ => "Anomaly"
            };
        }

        // Keep all other existing methods unchanged...
        public async Task<IEnumerable<PunchResponseDto>> GetAllAsync(Guid userId, CancellationToken cancellationToken)
        {
            _logger.LogInformation("Retrieving all punches for user {UserId}", userId);

            try
            {
                var punches = await _context.Punches
                    .Where(p => p.UserId == userId)
                    .Select(p => new PunchResponseDto
                    {
                        Id = p.Id,
                        UserId = p.UserId,
                        FirstClockInTime = p.FirstClockInTime,
                        FirstClockOutTime = p.FirstClockOutTime,
                        SecondClockInTime = p.SecondClockInTime,
                        SecondClockOutTime = p.SecondClockOutTime,
                        PunchInCount = p.PunchInCount,
                        PunchOutCount = p.PunchOutCount,
                        Status = p.Status,
                        IpAddress = p.IpAddress,
                        WfhOrWfo = p.WfhOrWfo
                    }).ToListAsync(cancellationToken);

                _logger.LogInformation("Successfully retrieved {Count} punches for user {UserId}", punches.Count, userId);
                return punches;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving punches for user {UserId}", userId);
                throw;
            }
        }

        public async Task<PunchResponseDto> GetByIdAsync(int id)
        {
            _logger.LogInformation("Retrieving punch with ID {PunchId}", id);

            try
            {
                var punch = await _context.Punches.FindAsync(id);
                if (punch == null)
                {
                    _logger.LogWarning("Punch with ID {PunchId} not found", id);
                    return null;
                }

                var result = new PunchResponseDto
                {
                    Id = punch.Id,
                    UserId = punch.UserId,
                    FirstClockInTime = punch.FirstClockInTime,
                    FirstClockOutTime = punch.FirstClockOutTime,
                    SecondClockInTime = punch.SecondClockInTime,
                    SecondClockOutTime = punch.SecondClockOutTime,
                    PunchInCount = punch.PunchInCount,
                    PunchOutCount = punch.PunchOutCount,
                    Status = punch.Status,
                    IpAddress = punch.IpAddress,
                    WfhOrWfo = punch.WfhOrWfo
                };

                _logger.LogInformation("Successfully retrieved punch with ID {PunchId} for user {UserId} - PunchInCount: {PunchInCount}, PunchOutCount: {PunchOutCount}", 
                    id, punch.UserId, punch.PunchInCount, punch.PunchOutCount);
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving punch with ID {PunchId}", id);
                throw;
            }
        }

        // All other methods remain the same...
        //public async Task<bool> RevertCompOffAsync(int punchId)
        //{
        //    _logger.LogInformation("Reverting comp-off for punch {PunchId}", punchId);

        //    try
        //    {
        //        var punch = await _context.Punches.FindAsync(punchId);
        //        if (punch == null)
        //        {
        //            _logger.LogWarning("Punch with ID {PunchId} not found for comp-off revert", punchId);
        //            return false; // controller returns 404
        //        }

        //        punch.IsCompoffReverted = true;
        //        _context.Punches.Update(punch);
        //        await _context.SaveChangesAsync();

        //        _logger.LogInformation("Successfully reverted comp-off for punch {PunchId}", punchId);
        //        return true;
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, "Error reverting comp-off for punch {PunchId}", punchId);
        //        throw;
        //    }
        //}

        public async Task<bool> MarkRequestedAsync(int punchId)
        {
            var punch = await _context.Punches.FindAsync(punchId);
            if (punch == null) return false;

            // Only allow request if it is an Anomaly
            if (punch.Status != PunchStatus.AN && punch.Status != PunchStatus.A)
                throw new InvalidOperationException("Only anomaly punches can be requested for approval/revert.");

            punch.IsRequested = true;
            punch.IsApplied = DateTime.UtcNow;
            _context.Punches.Update(punch);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> ApprovedAsync(int punchId)
        {
            var punch = await _context.Punches.FindAsync(punchId);
            if (punch == null) return false;

            if (!punch.IsRequested || (punch.Status != PunchStatus.AN && punch.Status != PunchStatus.A))
                throw new InvalidOperationException("Only requested anomalies can be approved.");

            if (punch.IsRejected)
                throw new InvalidOperationException("This anomaly has been rejected and cannot be approved.");

            // 👇 NEW: decide if this day has half-day leave
            bool hasHalfDayLeave = await HasHalfDayApprovedLeaveForPunchAsync(punch);

            // ✅ Approval implies revert, but respect half-day leave
            punch.Status = hasHalfDayLeave ? PunchStatus.HL : PunchStatus.P;
            punch.IsApproved = true;
            punch.IsPenaltyReverted = true;
            punch.IsRejected = false;
            punch.Outstanding = null;

            _context.Punches.Update(punch);
            await _context.SaveChangesAsync();

            // existing payroll and penalty log logic unchanged
            if (punch.SchoolId is int sid)
            {
                var (_, anomalyRate) = await GetRatesAsync(sid);
                if (anomalyRate != 0m)
                    await AdjustPayrollLopForPunchAsync(punch, -anomalyRate);
            }

            var pl = await _context.PenaltyLogs.FirstOrDefaultAsync(x => x.PunchId == punchId);
            if (pl != null)
            {
                pl.UpdatedAt = DateTime.UtcNow;
                _context.PenaltyLogs.Update(pl);
                await _context.SaveChangesAsync();
            }

            return true;
        }



        public async Task<bool> RevertPenaltyRevertedAsync(int punchId)
        {
            var punch = await _context.Punches.FindAsync(punchId);
            if (punch == null) return false;

            if (punch.Status != PunchStatus.AN && punch.Status != PunchStatus.A)
                throw new InvalidOperationException("Only anomaly punches can be reverted.");

            if (punch.IsRejected)
                throw new InvalidOperationException("This anomaly has been rejected and cannot be reverted.");

            // 👇 NEW: decide if this day has half-day leave
            bool hasHalfDayLeave = await HasHalfDayApprovedLeaveForPunchAsync(punch);

            // ✅ Revert anomaly: HL on half-day-leave days, P otherwise
            punch.Status = hasHalfDayLeave ? PunchStatus.HL : PunchStatus.P;
            punch.IsPenaltyReverted = true;
            punch.IsApproved = true;
            punch.IsRejected = false;
            punch.Outstanding = null;

            _context.Punches.Update(punch);
            await _context.SaveChangesAsync();

            // existing payroll & penalty-log adjustment stays the same
            if (punch.SchoolId is int sid)
            {
                var (_, anomalyRate) = await GetRatesAsync(sid);
                if (anomalyRate != 0m)
                    await AdjustPayrollLopForPunchAsync(punch, -anomalyRate);
            }

            var pl = await _context.PenaltyLogs.FirstOrDefaultAsync(x => x.PunchId == punchId);
            if (pl != null)
            {
                pl.UpdatedAt = DateTime.UtcNow;
                _context.PenaltyLogs.Update(pl);
                await _context.SaveChangesAsync();
            }

            return true;
        }

        public async Task<bool> RejectedAsync(int punchId)
        {
            var punch = await _context.Punches.FindAsync(punchId);
            if (punch == null) return false;

            if (punch.Status != PunchStatus.AN && punch.Status != PunchStatus.A)
                throw new InvalidOperationException("Only anomaly punches can be rejected.");

            // ✅ Rejection must disable approve/revert
            punch.IsRejected = true;
            punch.IsApproved = false;
            punch.IsPenaltyReverted = false;

            _context.Punches.Update(punch);
            await _context.SaveChangesAsync();

            var pl = await _context.PenaltyLogs.FirstOrDefaultAsync(x => x.PunchId == punchId);
            if (pl != null)
            {
                pl.UpdatedAt = DateTime.UtcNow;
                _context.PenaltyLogs.Update(pl);
                await _context.SaveChangesAsync();
            }

            return true;
        }



        public async Task<bool> DeleteAsync(int id)
        {
            _logger.LogInformation("Deleting punch with ID {PunchId}", id);

            try
            {
                var punch = await _context.Punches.FirstOrDefaultAsync(x => x.Id == id);
                if (punch == null)
                {
                    _logger.LogWarning("Punch with ID {PunchId} not found for deletion", id);
                    return false; // controller returns 404
                }

                // Business rule: allow delete only when Present
                if (punch.Status != PunchStatus.P)
                {
                    _logger.LogWarning("Refusing to delete Punch {PunchId} because status is {Status}. Only 'P' can be deleted.",
                        id, punch.Status);
                    return false; // controller will map to 404; keep controller unchanged
                }

                // Remove dependents first, then the punch
                await using var tx = await _context.Database.BeginTransactionAsync();

                // Delete CompOffs referencing this punch (if any)
                var compOffs = await _context.CompOffs
                    .Where(c => c.PunchId == id)
                    .ToListAsync();
                if (compOffs.Count > 0)
                {
                    _logger.LogInformation("Deleting {Count} CompOff(s) linked to Punch {PunchId}", compOffs.Count, id);
                    _context.CompOffs.RemoveRange(compOffs);
                    await _context.SaveChangesAsync();
                }

                // Delete PenaltyLogs referencing this punch (if any)
                var penaltyLogs = await _context.PenaltyLogs
                    .Where(p => p.PunchId == id)
                    .ToListAsync();
                if (penaltyLogs.Count > 0)
                {
                    _logger.LogInformation("Deleting {Count} PenaltyLog(s) linked to Punch {PunchId}", penaltyLogs.Count, id);
                    _context.PenaltyLogs.RemoveRange(penaltyLogs);
                    await _context.SaveChangesAsync();
                }

                // Finally delete the punch
                _context.Punches.Remove(punch);
                await _context.SaveChangesAsync();

                await tx.CommitAsync();

                _logger.LogInformation("Successfully deleted punch with ID {PunchId}", id);
                return true;
            }
            catch (DbUpdateException dbEx)
            {
                var detail = dbEx.InnerException?.Message ?? dbEx.Message;
                _logger.LogError(dbEx, "DB update error while deleting Punch {PunchId}. Detail: {Detail}", id, detail);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error deleting punch with ID {PunchId}", id);
                return false;
            }
        }

        private async Task<List<HolidayDto>> FetchHolidaysForSchoolAsync(int schoolId, CancellationToken ct)
        {
            try
            {
                // Build the correct endpoint - replace placeholder or append schoolId properly
                var endpoint = $"{ApiConstants.GetHolidaysBySchool}/{schoolId}";
                
                _logger.LogDebug("Fetching holidays for SchoolId {SchoolId} from endpoint: {Endpoint}", 
                    schoolId, endpoint);
                
                var result = await _userClient.GetAsync<Result<List<HolidayDto>>>(endpoint);

                if (result?.Success == true && result.Data != null)
                {
                    _logger.LogInformation("Successfully fetched {Count} holidays for SchoolId {SchoolId}", 
                        result.Data.Count, schoolId);
                    return result.Data;
                }

                _logger.LogWarning("FetchHolidaysForSchoolAsync returned no data or failed for SchoolId {SchoolId}", 
                    schoolId);
                return new List<HolidayDto>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching holidays for SchoolId {SchoolId}", schoolId);
                return new List<HolidayDto>(); // Return empty list to allow processing to continue
            }
        }

        private static bool IsHolidayOnDate(IEnumerable<HolidayDto> holidays, DateTime dateLocal)
        {
            var d = dateLocal.Date;
            return holidays.Any(h => h.Date.Date <= d && h.Date.Date >= d);
        }

        private static string? GetWorkWeekCellForDate(WorkWeek ww, DateTime date)
        {
            // Assuming Day1..Day35 are mapped to day-of-month 1..35
            var dayNumber = date.Day;   // 1–31 in normal months

            if (dayNumber < 1 || dayNumber > 35)
                return null;

            var prop = typeof(WorkWeek).GetProperty($"Day{dayNumber}");
            return prop?.GetValue(ww) as string;
        }

        private static bool IsWeeklyOffDay(WorkWeek ww, DateTime date)
        {
            var cell = GetWorkWeekCellForDate(ww, date);
            // you can tweak the comparison if you allow "WO ", "wo", etc.
            return string.Equals(cell, "WO", StringComparison.OrdinalIgnoreCase);
        }


        private static readonly string[] _excludedRoles =
    new[] { "Parent", "security_user", "security_admin" , "guardian" };

        // Roles you want to INCLUDE when calling GetUsersByRole
        // Put the real role names your system uses for employees.
        // You can move this to appsettings if you want it configurable.
        private static readonly string[] _includedRoles =
            new[] { "it_head", "mis_admin", "library_admin", "asset_user", "admin", "super_admin", "library_user",
                "hrms_user", "transport_admin", "finance_account_admin","transport_driver","transport_caretaker",
                "visitor_admin","hrms_admin","visitor_user","asset_admin","teacher_academic_admin","finance_account_user" };

        public async Task<BackfillResult> MarkAbsencesForDateAsync(
    DateTime forDateLocal,
    bool skipOffAndHolidaysAndFullLeave = true,
    CancellationToken ct = default)
        {
            forDateLocal = forDateLocal.Date;

            // ---------- gather eligible users using GetAllUsers ----------
            var allUsers = new List<UserResponse>();
            try
            {
                _logger.LogInformation("Starting MarkAbsencesForDateAsync for {Date}. Fetching all users with school ID filter.", forDateLocal);

                // First, determine the school ID to filter by
                // Get school ID from the context of the request or from a default source
                int? targetSchoolId = null;

                // Try to get school ID from the latest punch record in the system
                var latestPunch = await _context.Punches
                    .OrderByDescending(p => p.AttendanceDate)
                    .Select(p => (int?)p.SchoolId)
                    .FirstOrDefaultAsync(ct);

                if (latestPunch.HasValue && latestPunch.Value > 0)
                {
                    targetSchoolId = latestPunch.Value;
                }

                // If we have a school ID, fetch users for that school
                if (targetSchoolId.HasValue)
                {
                    var resp = await _userClient.PostAsAsync<Result<List<UserResponse>>>(
                        ApiConstants.GetAllUsers, 
                        new { schoolId = targetSchoolId.Value });

                    if (resp?.Success == true && resp.Data != null)
                    {
                        _logger.LogInformation("GetAllUsers for SchoolId {SchoolId} => {Count} users", targetSchoolId.Value, resp.Data.Count);
                        allUsers.AddRange(resp.Data);
                    }
                    else
                    {
                        _logger.LogWarning("GetAllUsers for SchoolId {SchoolId} returned no users or failed", targetSchoolId.Value);
                    }
                }
                else
                {
                    // Fallback: fetch all users without school filter
                    var resp = await _userClient.GetAsync<Result<List<UserResponse>>>(ApiConstants.GetAllUsers);

                    if (resp?.Success == true && resp.Data != null)
                    {
                        _logger.LogInformation("GetAllUsers (no filter) => {Count} users", resp.Data.Count);
                        allUsers.AddRange(resp.Data);
                    }
                    else
                    {
                        _logger.LogWarning("GetAllUsers (no filter) returned no users or failed");
                    }
                }

                var before = allUsers.Count;
                allUsers = allUsers.Where(u => u?.Id != null)
                                   .GroupBy(u => u!.Id!.Value)
                                   .Select(g => g.First())
                                   .ToList();
                _logger.LogInformation("After de-dup: {Count} (removed {Removed})", allUsers.Count, before - allUsers.Count);

                // Filter by status and roles (extract roles from UserResponse)
                var filtered = new List<UserResponse>();
                var inactive = 0; var excludedRole = 0;
                foreach (var u in allUsers)
                {
                    if (u.Status != UserStatus.Active) { inactive++; continue; }
                    
                    // Check if user has any excluded roles
                    if (u.Roles != null && u.Roles.Any(r => _excludedRoles.Contains(r, StringComparer.OrdinalIgnoreCase)))
                    { excludedRole++; continue; }
                    
                    // Check if user has at least one included role
                    if (u.Roles != null && u.Roles.Any(r => _includedRoles.Contains(r, StringComparer.OrdinalIgnoreCase)))
                    {
                        filtered.Add(u);
                    }
                }
                _logger.LogWarning("Filter stats — Inactive: {I}, ExcludedRole: {R}, Final: {F}", inactive, excludedRole, filtered.Count);
                allUsers = filtered;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "GetAllUsers path failed; trying fallback from local tables.");
                allUsers.Clear();
            }

            if (allUsers.Count == 0)
            {
                _logger.LogWarning("Path A returned 0 users, attempting fallback Path B");

                var candidateIds = await _context.AssignWorkWeeks.Select(a => (Guid?)a.UserId)
                    .Union(_context.Punches.Select(p => (Guid?)p.UserId))
                    .Union(_context.StaffLeave.Where(l => l.UserId != Guid.Empty).Select(l => (Guid?)l.UserId))
                    .Union(_context.AssignRules.Where(a => a.UserId != null).Select(a => (Guid?)a.UserId))
                    .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToListAsync(ct);

                var validated = new List<UserResponse>();
                foreach (var userId in candidateIds)
                {
                    ct.ThrowIfCancellationRequested();
                    var v = await ValidateUserWithDetailsAsync(userId);
                    if (!v.IsValid || v.UserData == null) continue;

                    var u = v.UserData;
                    if (u.Roles != null && u.Roles.Any(r => _excludedRoles.Contains(r, StringComparer.OrdinalIgnoreCase))) continue;
                    if (u.Status == UserStatus.Active) validated.Add(u);
                }
                allUsers = validated.GroupBy(u => u!.Id!.Value).Select(g => g.First()).ToList();
                _logger.LogInformation("Path B final user count: {Count}", allUsers.Count);
            }

            if (allUsers.Count == 0)
            {
                _logger.LogWarning("No eligible users found for {Date}. Nothing to mark.", forDateLocal);
                return new BackfillResult(
                    ForDateLocal: forDateLocal,
                    TotalEligibleUsers: 0,
                    AlreadyHadPunch: 0,
                    markedHoliday: 0,
                    markedWeeklyOff: 0,
                    MarkedAbsent: 0,
                    markedFullLeave: 0,
                    markedHalfLeave: 0,
                    markedAbsent: 0,
                    SkippedByCalendarOrLeave: 0);
            }

            // --- NEW: cache holidays per schoolId ---
            var holidaysBySchool = new Dictionary<int, List<HolidayDto>>();

            // Helper local function to get a user's schoolId
            async Task<int?> GetUserSchoolIdAsync(Guid userId, UserResponse? userFromSms, CancellationToken token)
            {
                // 1) Try latest punch for this user
                var latestPunchSchoolId = await _context.Punches
                    .Where(p => p.UserId == userId)
                    .OrderByDescending(p => p.AttendanceDate)
                    .Select(p => (int?)p.SchoolId)
                    .FirstOrDefaultAsync(token);

                if (latestPunchSchoolId.HasValue && latestPunchSchoolId.Value > 0)
                    return latestPunchSchoolId.Value;

                // 2) Fallback: if SMS user payload contains SchoolId, use it
                if (userFromSms?.SchoolId > 0)
                    return userFromSms.SchoolId;

                return null;
            }

            // --- Holiday? (only if we have a schoolId) ---
            int already = 0, createdH = 0, createdWO = 0, createdL = 0, createdHL = 0, createdA = 0, skipped = 0;

            var start = forDateLocal.Date;
            var end = start.AddDays(1);
            var day = DateOnly.FromDateTime(start);

            foreach (var user in allUsers)
            {
                ct.ThrowIfCancellationRequested();
                var userId = user.Id!.Value;

                // If any punch exists that touches the date, don't add another
                var hasAny = await _context.Punches.AnyAsync(p =>
                        p.UserId == userId &&
                       ((p.AttendanceDate == day) ||
                        (p.FirstClockInTime >= start && p.FirstClockInTime < end) ||
                        (p.FirstClockOutTime >= start && p.FirstClockOutTime < end) ||
                        (p.SecondClockInTime >= start && p.SecondClockInTime < end) ||
                        (p.SecondClockOutTime >= start && p.SecondClockOutTime < end)),
                        ct);

                if (hasAny) { already++; continue; }

                // --- NEW: resolve schoolId per user from previous punch (or SMS fallback) ---
                var schoolId = await GetUserSchoolIdAsync(userId, user, ct);

                // --- Holiday? (only if we have a schoolId) ---
                if (schoolId.HasValue && schoolId.Value > 0)
                {
                    if (!holidaysBySchool.TryGetValue(schoolId.Value, out var holidays))
                    {
                        holidays = await FetchHolidaysForSchoolAsync(schoolId.Value, ct);
                        holidaysBySchool[schoolId.Value] = holidays;
                    }

                    if (IsHolidayOnDate(holidaysBySchool[schoolId.Value], forDateLocal))
                    {
                        // you asked to mark a Holiday punch
                        var punchH = new Punch
                        {
                            UserId = userId,
                            AttendanceDate = day,
                            Status = PunchStatus.H,
                            IpAddress = "SYSTEM",
                            SchoolId = schoolId.Value
                        };
                        _context.Punches.Add(punchH);
                        await _context.SaveChangesAsync(ct);
                        createdH++;
                        continue;
                    }
                }
                else
                {
                    _logger.LogDebug("No schoolId resolved for user {UserId} on {Date}. Skipping holiday check.", userId, forDateLocal);
                }

                // Weekly Off from WorkWeekRule?
                var ww = await GetAssignedWorkWeekForUserAsync(userId, forDateLocal, ct);
                if (ww != null)
                {
                    var cell = GetWorkDayType(ww, forDateLocal);

                    // NEW: check if this Off comes from a real Weekly Off (WO) cell
                    var isWeeklyOff = IsWeeklyOffDay(ww, forDateLocal);

                    if (cell == WorkDayType.Off)
                    {
                        // Check if there's already a punch record for this user on this date
                        var existingPunch = await _context.Punches
                            .FirstOrDefaultAsync(p => p.UserId == userId && p.AttendanceDate == day, ct);

                        if (existingPunch != null)
                        {
                            // User has a punch on an Off day
                            existingPunch.Status = PunchStatus.P;

                            // Only treat it as WeekWork (and give CompOff) if the rule says WO
                            if (isWeeklyOff)
                            {
                                existingPunch.IsWeekWork = true;
                                _context.Punches.Update(existingPunch);
                                await _context.SaveChangesAsync(ct);

                                // Create CompOff record ONLY for Weekly Off (WO)
                                var compOff = new CompOff
                                {
                                    UserId = userId,
                                    PunchId = existingPunch.Id,
                                    Status = CompOffStatus.Pending,
                                    CreatedAt = DateTime.UtcNow
                                };
                                _context.CompOffs.Add(compOff);
                                await _context.SaveChangesAsync(ct);

                                _logger.LogInformation(
                                    "User {UserId} worked on WEEKLY OFF {Date}. Created CompOff record {CompOffId}",
                                    userId, forDateLocal, compOff.Id);
                            }
                            else
                            {
                                // Off for some other reason (e.g. special off, calendar off)
                                // Mark present but DO NOT create CompOff
                                existingPunch.IsWeekWork = false;
                                _context.Punches.Update(existingPunch);
                                await _context.SaveChangesAsync(ct);

                                _logger.LogInformation(
                                    "User {UserId} worked on OFF day {Date} (not WO). Marked present without CompOff.",
                                    userId, forDateLocal);
                            }

                            createdWO++; // or split into two counters if you want
                            continue;
                        }
                        else
                        {
                            // No punch exists
                            // If it's a Weekly Off (WO) mark as WO; otherwise mark some other off/holiday status
                            var statusForOff = isWeeklyOff ? PunchStatus.WO : PunchStatus.H; // or a custom Off status

                            var wo = new Punch
                            {
                                UserId = userId,
                                AttendanceDate = day,
                                Status = statusForOff,
                                IpAddress = "SYSTEM",
                                SchoolId = schoolId ?? 0
                            };
                            _context.Punches.Add(wo);
                            await _context.SaveChangesAsync(ct);

                            _logger.LogInformation(
                                "Created {Status} punch for user {UserId} on {Date} from WorkWeek rule.",
                                statusForOff, userId, forDateLocal);

                            createdWO++;
                            continue;
                        }
                    }
                }

                // Leave check (full vs half day)
                // Leave check (Duty Leave => mark Present; otherwise full vs half day)
                var leave = await _context.StaffLeave
                    .Include(l => l.LeaveName)
                        .ThenInclude(ar => ar.RulesApplied)
                    .FirstOrDefaultAsync(l =>
                        l.UserId == userId &&
                        l.StrtDate!.Value.Date <= forDateLocal &&
                        l.EndDate!.Value.Date >= forDateLocal &&
                        l.Status == "Approved",
                        ct);

                if (leave != null)
                {
                    // If the applied leave type is "Duty Leave", mark as Present
                    if (leave.LeaveName?.RulesApplied?.DutyLeave == true)
                    {
                        var p = new Punch
                        {
                            UserId = userId,
                            AttendanceDate = day,
                            Status = PunchStatus.P, // treat Duty Leave as Present
                            IpAddress = "SYSTEM",
                            SchoolId = schoolId ?? 0
                        };
                        _context.Punches.Add(p);
                        await _context.SaveChangesAsync(ct);
                        createdWO++; // or a separate counter like createdPresentFromDutyLeave if you prefer
                        continue;
                    }

                    // Otherwise fall back to your existing full/half leave logic
                    bool firstHalf = leave.SelectHalf1 == StaffLeave.SelectHalf.FirstHalf;
                    bool secondHalf = leave.SelectHalf2 == StaffLeave.SelectHalf.SecondHalf;

                    if (firstHalf && secondHalf)
                    {
                        var p = new Punch
                        {
                            UserId = userId,
                            AttendanceDate = day,
                            Status = PunchStatus.L,
                            IpAddress = "SYSTEM",
                            SchoolId = schoolId ?? 0
                        };
                        _context.Punches.Add(p);
                        await _context.SaveChangesAsync(ct);
                        createdL++;
                        continue;
                    }
                    else if (firstHalf || secondHalf)
                    {
                        var p = new Punch
                        {
                            UserId = userId,
                            AttendanceDate = day,
                            Status = PunchStatus.HL,
                            IpAddress = "SYSTEM",
                            SchoolId = schoolId ?? 0
                        };
                        _context.Punches.Add(p);
                        await _context.SaveChangesAsync(ct);
                        createdHL++;
                        continue;
                    }
                }


                // Otherwise Absent
                var absent = new Punch
                {
                    UserId = userId,
                    AttendanceDate = day,
                    Status = PunchStatus.A,
                    IpAddress = "SYSTEM",
                    SchoolId = schoolId ?? 0,
                    Outstanding = 1
                };
                _context.Punches.Add(absent);
                await _context.SaveChangesAsync(ct);
                createdA++;

                // Create PenaltyLog for Absent status
                var penaltyLog = new PenaltyLog
                {
                    UserId = userId,
                    PunchId = absent.Id,
                    AnomalyType = "Absent",
                    PenaltyType = "Full Day",
                    LeaveType = "Loss of Pay",
                    Deduction = "1",
                    Month = forDateLocal.ToString("MMMM yyyy"),
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                _context.PenaltyLogs.Add(penaltyLog);
                await _context.SaveChangesAsync(ct);

                _logger.LogInformation("Created PenaltyLog for absent user {UserId} on {Date} with PunchId {PunchId}", 
                    userId, forDateLocal, absent.Id);
            }

            _logger.LogInformation(
                "Backfill {Date} — Users={Total}, Already={Already}, H={H}, WO={WO}, L={L}, HL={HL}, A={A}, Skipped={Skipped}",
                forDateLocal, allUsers.Count, already, createdH, createdWO, createdL, createdHL, createdA, skipped);

            var createdTotal = createdH + createdWO + createdL + createdHL + createdA;

            return new BackfillResult(
                ForDateLocal: forDateLocal,
                TotalEligibleUsers: allUsers.Count,
                AlreadyHadPunch: already,
                markedHoliday: createdH,
                markedWeeklyOff: createdWO,
                MarkedAbsent: createdA,
                markedFullLeave: createdL,
                markedHalfLeave: createdHL,
                markedAbsent: createdA,
                SkippedByCalendarOrLeave: skipped);
        }


    }
}
