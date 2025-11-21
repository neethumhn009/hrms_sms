using System;

namespace HRMS.Services.EmailService
{
    public interface IEmailService
    {
        Task SendEmailAsync(EmailRequest emailRequest);
    }
}