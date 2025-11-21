using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    public enum CourseType
    {
        Graduation,
        PostGraduation,
        Doctorate,
        Diploma,
        PreUniversity,
        Certification,
        Others
    }

    [Table("Certifications", Schema = "HRMS")]
    public class Certification
    {
        [Key] public int Id { get; set; }

        [Required] public Guid UserId { get; set; }

        [Required] public CourseType CourseType { get; set; }

        [Required, MaxLength(150)]
        public string CertificationTitle { get; set; }

        public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;

        public bool IsVerified { get; set; }
        public DateTime? VerifiedAtUtc { get; set; }
        [MaxLength(150)]
        public string? VerifiedBy { get; set; }
        public Guid? VerifiedByAdminId { get; set; }

        [Required, MaxLength(300)]
        public string FilePath { get; set; }
        [Required, MaxLength(160)]
        public string OriginalFileName { get; set; }
        [Required, MaxLength(100)]
        public string ContentType { get; set; }
        public long FileSizeBytes { get; set; }
    }
}