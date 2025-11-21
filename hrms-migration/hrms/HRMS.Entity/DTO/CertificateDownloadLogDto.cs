using System;

namespace HRMS.Entity.DTO
{
    public class CertificateDownloadLogDto
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public int CertificateId { get; set; }
        public DateTime DownloadDate { get; set; }
        public string IpAddress { get; set; } = string.Empty;
    }
}