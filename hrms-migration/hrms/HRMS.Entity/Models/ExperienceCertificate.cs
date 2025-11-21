using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("ExperienceCertificates", Schema = "HRMS")]
    public class ExperienceCertificate
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public int ResignationId { get; set; }
        public string CertificateFilePath { get; set; }
        public DateTime IssuedDate { get; set; }
    }
}