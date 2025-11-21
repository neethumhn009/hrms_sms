using HRMS.Entity.Common.Enum;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HRMS.Services.BackgroundServices
{
    public class ResignationBackgroundService : BackgroundService
    {
        private readonly ILogger<ResignationBackgroundService> _logger;
        private readonly IServiceProvider _serviceProvider;
        private readonly TimeSpan _period = TimeSpan.FromMinutes(2); // Run every 2 minutes for testing

        public ResignationBackgroundService(
            ILogger<ResignationBackgroundService> logger,
            IServiceProvider serviceProvider)
        {
            _logger = logger;
            _serviceProvider = serviceProvider;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Add initial delay to ensure application is fully started
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            
            using var timer = new PeriodicTimer(_period);
            
            while (!stoppingToken.IsCancellationRequested && 
                   await timer.WaitForNextTickAsync(stoppingToken))
            {
                await ProcessResignationAutomationAsync();
            }
        }

        private async Task ProcessResignationAutomationAsync()
        {
            _logger.LogInformation("===============================================");
            _logger.LogInformation("Starting automated resignation processing at {Time}", DateTime.UtcNow);
            _logger.LogInformation("Local time: {LocalTime}", DateTime.Now);

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var resignationService = scope.ServiceProvider.GetRequiredService<IResignationService>();
                var certificateService = scope.ServiceProvider.GetRequiredService<IExperienceCertificateService>();

                // 1. Auto-generate experience certificates for completed resignations
                await AutoGenerateExperienceCertificatesAsync(certificateService);

                // 2. Auto-approve due resignations
                var autoApprovalResult = await resignationService.AutoApproveDueTodayAsync();
                if (autoApprovalResult.Success && autoApprovalResult.Data > 0)
                {
                    _logger.LogInformation("Auto-approved {Count} resignation forms", autoApprovalResult.Data);
                }

                // 3. Send reminder notifications for pending resignations
                var remindersResult = await resignationService.SendPendingRemindersAsync();
                if (remindersResult.Success && remindersResult.Data > 0)
                {
                    _logger.LogInformation("Sent {Count} pending resignation reminders", remindersResult.Data);
                }

                // 4. Process overdue resignations
                var overdueResult = await resignationService.ProcessOverdueResignationsAsync();
                if (overdueResult.Success && overdueResult.Data > 0)
                {
                    _logger.LogInformation("Processed {Count} overdue resignations", overdueResult.Data);
                }

                _logger.LogInformation("Completed automated resignation processing at {Time}", DateTime.UtcNow);
                _logger.LogInformation("===============================================");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during automated resignation processing");
            }
        }

        private async Task AutoGenerateExperienceCertificatesAsync(IExperienceCertificateService certificateService)
        {
            _logger.LogInformation("🔍 Starting automatic experience certificate generation...");

            try
            {
                // Use the service method instead of duplicating logic
                var result = await certificateService.AutoGenerateForEligibleResignationsAsync();
                
                if (result.Success)
                {
                    _logger.LogInformation("✅ Auto-generation service completed successfully. Generated {Count} certificates", result.Data);
                }
                else
                {
                    _logger.LogWarning("❌ Auto-generation service failed: {Message}", result.Message);
                    if (result.Errors != null)
                    {
                        foreach (var error in result.Errors)
                        {
                            _logger.LogWarning("Error: {ErrorMessage}", error.ErrorMessage);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "💥 Error during automatic experience certificate generation");
            }
        }

        private async Task GenerateExperienceCertificatesAsync(IExperienceCertificateService certificateService)
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            
            var approvedResignations = await context.ResignationForms
                .Where(r => r.Status == ResignationStatus.Approved && 
                           r.ActualLastWorkingDay.HasValue && 
                           r.ActualLastWorkingDay.Value.Date <= DateTime.Now.Date)
                .ToListAsync();

            foreach (var resignation in approvedResignations)
            {
                try
                {
                    var existingCert = await context.ExperienceCertificates
                        .AnyAsync(c => c.ResignationId == resignation.Id);
                        
                    if (!existingCert)
                    {
                        await certificateService.GenerateAsync(resignation.Id);
                        _logger.LogInformation("Generated experience certificate for resignation {ResignationId}", resignation.Id);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to generate certificate for resignation {ResignationId}", resignation.Id);
                }
            }
        }
    }
}