using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.DTO.UserVerifyDTO;
using Microsoft.Extensions.Configuration;

namespace HRMS.Services.EmailService
{
    public class SendMissingInfoNotification
    {
        private readonly IEmailService _emailService;
        private readonly IConfiguration _configuration;
        public SendMissingInfoNotification(IEmailService emailService, IConfiguration configuration)
        {
            _emailService = emailService;

            _configuration = configuration;
        }

        public async Task<(bool success, string message)> SendMissingInfoNotificationAsync(
            UserResponse user,
            SchoolDto school,
            string subject,
            string plainBody)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(school.Email))
                    return (false, "School email not found.");

                if (string.IsNullOrWhiteSpace(school.SchoolName))
                    return (false, "School name not found.");

                if (string.IsNullOrWhiteSpace(user.Email))
                    return (false, "User email is not valid.");

                var htmlBody = System.Net.WebUtility.HtmlEncode(plainBody).Replace("\n", "<br/>");

                var emailContent = new EmailRequest
                {
                    FromEmail = school.Email,
                    FromName = school.SchoolName,
                    Subject = subject,
                    Body = htmlBody,
                    IsHtml = true,
                    ToEmail = user.Email
                };

                await _emailService.SendEmailAsync(emailContent);
                return (true, "Notification email sent successfully.");
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }
    }
}