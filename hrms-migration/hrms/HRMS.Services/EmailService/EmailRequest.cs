namespace HRMS.Services.EmailService
{
    public class EmailRequest
    {
        public string FromEmail { get; set; }
        public required string FromName { get; set; }
        public required string ToEmail { get; set; }
        public required string Subject { get; set; }
        public string Body { get; set; }
        public bool IsHtml { get; set; } = true;
    }
}