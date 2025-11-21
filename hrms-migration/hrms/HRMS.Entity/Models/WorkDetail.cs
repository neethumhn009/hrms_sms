using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    // Type of document stored (extend as needed)
    public enum WorkDocumentType
    {
        ExperienceCertificate,
        PaySlip,
        OfferLetter,
        RelievingLetter,
        Others
    }

    [Table("WorkDetails", Schema="HRMS")]
    public class WorkDetail
    {
        [Key] public int Id { get; set; }

        [Required] public Guid UserId { get; set; }              // Employee (Guid)

        [Required, MaxLength(150)]
        public string CompanyName { get; set; }                  // "Name" column in UI

        [MaxLength(1000)]
        public string? Description { get; set; }                 // Role / remarks

        [Required] public WorkDocumentType DocumentType { get; set; }

        public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;

        public bool IsVerified { get; set; }
        public DateTime? VerifiedAtUtc { get; set; }
        [MaxLength(150)]
        public string? VerifiedBy { get; set; }
        public Guid? VerifiedByAdminId { get; set; }             // Admin verifier (Guid)

        // File metadata
        [Required, MaxLength(300)]
        public string FilePath { get; set; }
        [Required, MaxLength(160)]
        public string OriginalFileName { get; set; }
        [Required, MaxLength(100)]
        public string ContentType { get; set; }
        public long FileSizeBytes { get; set; }
    }
}