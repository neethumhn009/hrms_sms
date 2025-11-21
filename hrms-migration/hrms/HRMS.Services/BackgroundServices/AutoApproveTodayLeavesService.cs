using HRMS.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

public class AutoApproveTodayLeavesService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AutoApproveTodayLeavesService> _logger;

    public AutoApproveTodayLeavesService(
        IServiceProvider serviceProvider,
        ILogger<AutoApproveTodayLeavesService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.Now;

            // Example: run every day at 23:59 local time
            var nextRun = now.Date.AddDays(1).AddMinutes(-1); // 23:59 today
            if (now > nextRun)
                nextRun = nextRun.AddDays(1);

            var delay = nextRun - now;
            _logger.LogInformation("AutoApproveTodayLeavesService: next run at {NextRun}", nextRun);

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }

            if (stoppingToken.IsCancellationRequested)
                break;

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var leaveService = scope.ServiceProvider.GetRequiredService<ILeaveService>();

                var today = DateTime.Today;
                var count = await leaveService.AutoApprovePendingLeavesForDateAsync(today);

                _logger.LogInformation("Auto-approved {Count} pending leave(s) for {Date}", count, today);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error running auto-approve for today");
            }
        }
    }
}
