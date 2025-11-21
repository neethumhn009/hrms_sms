using HRMS.Entity.Models;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;

namespace HRMS.Services.Repositories
{
    public class EmailSender : IEmailSender
    {
        private readonly IConfiguration _config;
        private readonly ILogger<EmailSender> _logger;

        public EmailSender(IConfiguration config, ILogger<EmailSender> logger)
        {
            _config = config;
            _logger = logger;
        }

        public async Task SendOtpAsync(string email, string otp)
        {
            _logger.LogInformation("Sending OTP to {Email}", email);

            var smtpHost = _config["EmailSettings:SmtpHost"];
            var smtpPortStr = _config["EmailSettings:SmtpPort"];
            var smtpUser = _config["EmailSettings:SmtpUser"];
            var smtpPass = _config["EmailSettings:SmtpPass"];
            var fromEmail = _config["EmailSettings:FromEmail"];

            if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpPortStr) ||
                string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass) ||
                string.IsNullOrEmpty(fromEmail))
            {
                throw new InvalidOperationException("Email configuration is missing or incomplete");
            }

            var smtpPort = int.Parse(smtpPortStr);

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                Credentials = new NetworkCredential(smtpUser, smtpPass),
                EnableSsl = true
            };

            var mail = new MailMessage(fromEmail, email)
            {
                Subject = "Your OTP Code",
                Body = $"Your OTP code is: {otp}",
                IsBodyHtml = false
            };

            await client.SendMailAsync(mail);
        }

        public async Task SendResignationSubmittedAsync(ResignationForm resignation, string userEmail, string userName)
        {
            _logger.LogInformation("Sending resignation submitted email to {Email} for resignation {ResignationId}", 
                userEmail, resignation.Id);

            var smtpHost = _config["EmailSettings:SmtpHost"];
            var smtpPortStr = _config["EmailSettings:SmtpPort"];
            var smtpUser = _config["EmailSettings:SmtpUser"];
            var smtpPass = _config["EmailSettings:SmtpPass"];
            var fromEmail = _config["EmailSettings:FromEmail"];

            if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpPortStr) ||
                string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass) ||
                string.IsNullOrEmpty(fromEmail))
            {
                throw new InvalidOperationException("Email configuration is missing or incomplete");
            }

            var smtpPort = int.Parse(smtpPortStr);

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                Credentials = new NetworkCredential(smtpUser, smtpPass),
                EnableSsl = true
            };

            var subject = "Resignation Form Submitted - Confirmation";
            var body = $@"
                    Dear {userName},

                    Your resignation form has been successfully submitted with the following details:

                    Resignation ID: {resignation.Id}
                    Resignation Date: {resignation.ResignationDate:yyyy-MM-dd}
                    Reason: {resignation.Reason}
                    Last Working Day: {resignation.LastWorkingDay:yyyy-MM-dd}
                    Status: {resignation.Status}

                    Your resignation is currently under review. You will be notified of any updates.

                    Thank you,
                    HR Management System
                    ";

            var mail = new MailMessage(fromEmail, userEmail)
            {
                Subject = subject,
                Body = body,
                IsBodyHtml = false
            };

            await client.SendMailAsync(mail);
        }

        public async Task SendPendingResignationReminderAsync(ResignationForm resignation, UserResponse user)
        {
            _logger.LogInformation("Sending pending resignation reminder for resignation {ResignationId} to admin", 
                resignation.Id);
            
            // TODO: Implement your pending resignation reminder email logic here
            // Example: Send email to admin/HR about pending resignation
            await Task.CompletedTask;
        }

        public async Task SendAutoApprovalNotificationAsync(ResignationForm resignation, string email, string userName)
        {
            _logger.LogInformation("Sending auto-approval notification to {Email} for resignation {ResignationId}",
                email, resignation.Id);

            var smtpHost = _config["EmailSettings:SmtpHost"];
            var smtpPortStr = _config["EmailSettings:SmtpPort"];
            var smtpUser = _config["EmailSettings:SmtpUser"];
            var smtpPass = _config["EmailSettings:SmtpPass"];
            var fromEmail = _config["EmailSettings:FromEmail"];

            if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpPortStr) ||
                string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass) ||
                string.IsNullOrEmpty(fromEmail))
            {
                throw new InvalidOperationException("Email configuration is missing or incomplete");
            }

            var smtpPort = int.Parse(smtpPortStr);

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                Credentials = new NetworkCredential(smtpUser, smtpPass),
                EnableSsl = true
            };

            var subject = "Resignation Automatically Approved - Final Notice";
            var body = $@"
Dear {userName},

Your resignation has been automatically approved as your last working day has arrived.

Resignation Details:
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
• Resignation ID: {resignation.Id}
• Resignation Date: {resignation.ResignationDate?.ToString("yyyy-MM-dd") ?? "N/A"}
• Reason: {resignation.Reason?.ToString() ?? "N/A"}
• Last Working Day: {resignation.LastWorkingDay?.ToString("yyyy-MM-dd") ?? "N/A"}
• Actual Last Working Day: {resignation.ActualLastWorkingDay?.ToString("yyyy-MM-dd") ?? "N/A"}
• Status: APPROVED (Auto-Approved)
• Auto-Approved On: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

IMPORTANT NOTICE:
Your resignation is now officially approved and processed. As you have reached your last working day, please ensure you have completed the following:

✓ Handover of all assigned work and responsibilities
✓ Return of company property (ID card, laptop, access cards, etc.)
✓ Settlement of any pending dues or reimbursements
✓ Update your contact information for future correspondence

Next Steps:
• Your final settlement will be processed as per company policy
• Experience certificate will be generated and made available
• Please contact HR for any final documentation requirements

If you have any questions or need assistance with the final formalities, please contact the HR department immediately.

Thank you for your valuable service and contribution to our organization. We wish you all the best for your future endeavors.

Best regards,
HR Management System
Human Resources Department

---
This is an automated notification. Please do not reply to this email.
For any queries, please contact: hr@yourcompany.com
                ";

            var mail = new MailMessage(fromEmail, email)
            {
                Subject = subject,
                Body = body,
                IsBodyHtml = false
            };

            try
            {
                await client.SendMailAsync(mail);
                _logger.LogInformation("Auto-approval notification sent successfully to {Email} for resignation {ResignationId}",
                    email, resignation.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send auto-approval notification to {Email} for resignation {ResignationId}",
                    email, resignation.Id);
                throw;
            }
        }
    }
}
