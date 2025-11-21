using System;

namespace HRMS.Entity.DTO
{
    public class ExperienceCertificateDto
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }

        public string? StaffId { get; set; }
        public string? PhoneNumber { get; set; }
        public int ResignationId { get; set; }
        public string CertificateFilePath { get; set; } = string.Empty;
        public DateTime IssuedDate { get; set; }
    }
}