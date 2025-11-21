using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("CertificateDownloadLogs", Schema = "HRMS")]
    public class CertificateDownloadLog
    {
        [Key]
        public int Id { get; set; }
        public int CertificateId { get; set; }
        public Guid UserId { get; set; }
        public DateTime DownloadDate { get; set; }
        [MaxLength(45)]
        public string IpAddress { get; set; } = string.Empty;

        // Navigation properties
        [ForeignKey("CertificateId")]
        public virtual ExperienceCertificate? Certificate { get; set; }
    }
}