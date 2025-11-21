using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace HRMS.Services.EmailService
{
    public class EmailService : IEmailService
    {

        private readonly IConfiguration _configuration;

        public EmailService(IConfiguration configuration)
        {
            _configuration = configuration;
        }
        public async Task SendEmailAsync(EmailRequest emailRequest)
        {
            var smtpSettings = _configuration.GetSection("EmailSettings");

            // Validate SMTP settings
            if (smtpSettings == null)
            {
                throw new InvalidOperationException("SMTP settings are not configured.");
            }

            var smtpServer = smtpSettings["SmtpHost"];
            var smtpPort = smtpSettings["SmtpPort"];
            var senderEmail = smtpSettings["FromEmail"];
            var senderPassword = smtpSettings["SmtpPass"];
            var senderName = smtpSettings["SmtpUser"];

            if (string.IsNullOrEmpty(smtpServer) || string.IsNullOrEmpty(smtpPort) ||
                string.IsNullOrEmpty(senderEmail) || string.IsNullOrEmpty(senderPassword))
            {
                throw new InvalidOperationException("One or more SMTP settings are missing.");
            }

            // Create SMTP client
            using var smtpClient = new SmtpClient(smtpServer)
            {
                Port = int.Parse(smtpPort),
                Credentials = new NetworkCredential(senderEmail, senderPassword),
                EnableSsl = true // Use SSL/TLS
            };

            // Create email message
            var mailMessage = new MailMessage
            {
                From = new MailAddress(emailRequest.FromEmail ?? senderEmail, emailRequest.FromName ?? senderName),
                Subject = emailRequest.Subject,
                Body = emailRequest.Body,
                IsBodyHtml = emailRequest.IsHtml
            };

            mailMessage.To.Add(emailRequest.ToEmail);

            // Send email
            try
            {
                Console.WriteLine("Starting mail send service...");
                await smtpClient.SendMailAsync(mailMessage);
                Console.WriteLine("Email sent successfully.");
            }
            catch (SmtpException ex)
            {
                Console.WriteLine($"SMTP error: {ex.Message}");
                throw; // Re-throw the exception for the caller to handle
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error sending email: {ex.Message}");
                throw; // Re-throw the exception for the caller to handle
            }
        }
    }
}