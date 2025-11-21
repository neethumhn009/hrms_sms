using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SMSystem.Services.Interfaces;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace HRMS.Services.Common.Helpers
{
    public class DailyAbsenceScheduler : BackgroundService
    {
        private readonly IServiceProvider _sp;
        private readonly ILogger<DailyAbsenceScheduler> _logger;

        // Windows: "India Standard Time"  | Linux: "Asia/Kolkata"
        private readonly TimeZoneInfo _ist =
            TryFindTz("Asia/Kolkata") ?? TryFindTz("India Standard Time") ?? TimeZoneInfo.Local;

        public DailyAbsenceScheduler(IServiceProvider sp, ILogger<DailyAbsenceScheduler> logger)
        {
            _sp = sp; 
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var nowUtc = DateTime.UtcNow;
                var nowIst = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, _ist);

                // Calculate next 12:05 AM IST
                var nextRunIst = nowIst.Date.AddDays(1).AddMinutes(5); // Tomorrow at 12:05 AM
                
                var delay = nextRunIst - nowIst;
                
                _logger.LogInformation(
                    "DailyAbsenceScheduler: Next run at {NextRunIst} IST (in {Hours}h {Minutes}m {Seconds}s)", 
                    nextRunIst, 
                    (int)delay.TotalHours, 
                    delay.Minutes, 
                    delay.Seconds);
                
                try 
                { 
                    await Task.Delay(delay, stoppingToken); 
                }
                catch (TaskCanceledException) 
                { 
                    break; 
                }

                if (stoppingToken.IsCancellationRequested) break;

                try
                {
                    using var scope = _sp.CreateScope();
                    var svc = scope.ServiceProvider.GetRequiredService<IPunchService>();

                    var runNowIst = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _ist);
                    var forDateIst = runNowIst.Date.AddDays(-1); // Mark absent for yesterday

                    _logger.LogInformation("Starting absence marking for date {ForDate}", forDateIst);

                    var result = await svc.MarkAbsencesForDateAsync(
                        forDateIst,
                        skipOffAndHolidaysAndFullLeave: true,
                        stoppingToken);

                    _logger.LogInformation(
                        "Absent backfill completed for {Date}: Eligible={Eligible}, Already={Already}, Skipped={Skipped}, Marked={Marked}",
                        result.ForDateLocal,
                        result.TotalEligibleUsers,
                        result.AlreadyHadPunch,
                        result.SkippedByCalendarOrLeave,
                        result.MarkedAbsent);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Daily absence backfill failed");
                }
            }
        }

        private static TimeZoneInfo? TryFindTz(string id)
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch { return null; }
        }
    }
}
