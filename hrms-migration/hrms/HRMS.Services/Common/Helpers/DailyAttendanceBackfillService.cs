using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Common.Helpers
{
    public sealed class BackfillOptions
    {
        public string TimeZoneId { get; set; } = "Asia/Kolkata";
        public bool CreateRowsOnHoliday { get; set; } = false; // usually false
        public bool CreateRowsOnWeeklyOff { get; set; } = false; // usually false
    }

    public sealed class DailyAttendanceBackfillService : BackgroundService
    {
        private static readonly HashSet<string> SkipRoles =
            new(StringComparer.OrdinalIgnoreCase) { "Parent", "security_user", "security_admin" };

        private readonly IServiceProvider _sp;
        private readonly ILogger<DailyAttendanceBackfillService> _logger;
        private readonly TimeZoneInfo _tz;
        private readonly BackfillOptions _opts;

        public DailyAttendanceBackfillService(
            IServiceProvider sp,
            IOptions<BackfillOptions> options,
            ILogger<DailyAttendanceBackfillService> logger)
        {
            _sp = sp;
            _opts = options.Value;
            _tz = TimeZoneInfo.FindSystemTimeZoneById(_opts.TimeZoneId);
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var nowLocal = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, _tz);
                var nextMidnight = nowLocal.Date.AddDays(1);   // 12:00 AM local
                var delay = nextMidnight - nowLocal;

                try { await Task.Delay(delay, stoppingToken); }
                catch (TaskCanceledException) { break; }

                try { await RunOnce(stoppingToken); }
                catch (Exception ex) { _logger.LogError(ex, "Nightly backfill run failed"); }
            }
        }

        public async Task RunOnce(CancellationToken ct)
        {
            var runLocal = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, _tz);
            var targetDate = DateOnly.FromDateTime(runLocal.AddDays(-1).Date);

            using var scope = _sp.CreateScope();
            var ctx = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var http = scope.ServiceProvider.GetRequiredService<IGenericUserClientRepository>(); // whatever your _userClient type is
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<DailyAttendanceBackfillService>>();

            logger.LogInformation("Backfilling attendance for {TargetDate:d}", targetDate);

            // 1) Fetch users (Active + role-filtered)
            var usersResult = await http.GetAsync<Result<List<UserResponse>>>(ApiConstants.GetAllUsers);
            var users = usersResult?.Data ?? new();

            var eligible = users
                .Where(u => u.Id.HasValue
                         && u.Status == UserStatus.Active
                         && (u.Roles == null || !u.Roles.Any(r => SkipRoles.Contains(r))))
                .Select(u => u.Id!.Value)
                .ToList();

            // 2) Preload leaves for the day (to avoid per-user queries)
            var targetDateTime = targetDate.ToDateTime(TimeOnly.MinValue);
            var leaves = await ctx.StaffLeave
                .Where(l => l.Status == "Approved"
                         && l.StrtDate!.Value.Date <= targetDateTime.Date
                         && l.EndDate!.Value.Date >= targetDateTime.Date)
                .GroupBy(l => l.UserId)
                .ToDictionaryAsync(g => g.Key, g => g.ToList(), ct);

            // 3) Preload latest WorkWeek assignment per user
            var wwLookup = await ctx.AssignWorkWeeks
                .Include(a => a.WorkWeekRule)
                .Where(a => eligible.Contains(a.UserId) && a.EffectiveFrom <= targetDateTime)
                .GroupBy(a => a.UserId)
                .Select(g => g.OrderByDescending(a => a.EffectiveFrom).First())
                .ToDictionaryAsync(a => a.UserId, a => a.WorkWeekRule, ct);

            // 4) Holiday for the date
            var isHoliday = await IsPublicHolidayAsync(ctx, targetDateTime);

            foreach (var userId in eligible)
            {
                if (ct.IsCancellationRequested) break;

                // Already has any punch row for this date?
                bool hasRow = await ctx.Punches.AnyAsync(
                    p => p.UserId == userId && p.AttendanceDate == targetDate, ct);
                if (hasRow) continue;

                // Skip weekly off / holiday per options
                var ww = wwLookup.GetValueOrDefault(userId);
                if (ww == null)
                {
                    logger.LogWarning("Skipping user {UserId} - no workweek assigned", userId);
                    continue; // or choose to mark A; current behavior: skip when rule missing
                }

                var dayType = GetWorkDayType(ww, targetDateTime);
                if (dayType == WorkDayType.Off && !_opts.CreateRowsOnWeeklyOff)
                    continue;

                if (isHoliday && !_opts.CreateRowsOnHoliday)
                    continue;

                // Leave precedence
                PunchStatus statusToWrite = PunchStatus.A;
                if (leaves.TryGetValue(userId, out var userLeaves))
                {
                    var leave = userLeaves.FirstOrDefault();
                    if (leave != null)
                    {
                        bool full = leave.SelectHalf1 == StaffLeave.SelectHalf.FirstHalf &&
                                    leave.SelectHalf2 == StaffLeave.SelectHalf.SecondHalf;
                        bool half = (leave.SelectHalf1 == StaffLeave.SelectHalf.FirstHalf &&
                                     leave.SelectHalf2 == StaffLeave.SelectHalf.FirstHalf)
                                 || (leave.SelectHalf1 == StaffLeave.SelectHalf.SecondHalf &&
                                     leave.SelectHalf2 == StaffLeave.SelectHalf.SecondHalf);

                        if (full) statusToWrite = PunchStatus.L;
                        else if (half) statusToWrite = PunchStatus.HL;
                    }
                }

                // 5) Create the backfilled row
                var punch = new Punch
                {
                    UserId = userId,
                    AttendanceDate = targetDate,
                    Status = statusToWrite,
                    IpAddress = "SYSTEM"
                };

                // Make these helpers null-safe: they should tolerate "all times null"
                UpdatePunchCounts(punch);
                UpdateTimeCalculations(punch);

                ctx.Punches.Add(punch);
            }

            await ctx.SaveChangesAsync(ct);
            logger.LogInformation("Backfill complete for {TargetDate:d}", targetDate);
        }

        // You can keep holiday logic centralized; stub calls into your service/db here:
        private static async Task<bool> IsPublicHolidayAsync(ApplicationDbContext ctx, DateTime date)
            => false; // wire it to your holiday calendar table if available

        // Local copy of your workday type helper (same as in your service):
        private static WorkDayType GetWorkDayType(WorkWeek rule, DateTime date)
        {
            var week = Math.Clamp(((date.Day - 1) / 7) + 1, 1, 5);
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

        // These two helpers are the same ones you call in CreateAsync:
        private static void UpdatePunchCounts(Punch p) { /* no-op or your existing logic */ }
        private static void UpdateTimeCalculations(Punch p) { /* no-op or your existing logic */ }
    }

}
