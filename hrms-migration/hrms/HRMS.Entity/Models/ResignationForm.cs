using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HRMS.Entity.Common.Enum;

namespace HRMS.Entity.Models
{
    [Table("ResignationForm", Schema = "HRMS")]
    public class ResignationForm
    {
        [Key]
        public int Id { get; set; }
        public Guid? UserId { get; set; }
        public DateTime? ResignationDate { get; set; } // Date of application
        [MaxLength(500)]
        public ResignationReason? Reason { get; set; } // Resignation reason
        public DateTime? ActualLastWorkingDay { get; set; } // Actual last working day
        public DateTime? LastWorkingDay { get; set; } // Last working day
        public int? NoticePeriod { get; set; } // Notice period
        public int? Shortfall { get; set; } // Shortfall notice period - actual last working day
        [MaxLength(1000)]
        public string? ResignationLetter { get; set; } // Resignation letter description
        [MaxLength(255)]
        public string? ResignationLetterFilePath { get; set; } // File path for uploaded resignation letter
        [MaxLength(100)]
        public string? ResignationLetterFileName { get; set; } // Original file name
        [MaxLength(10)]
        public string? ResignationLetterFileExtension { get; set; } // File extension (.pdf, .doc, .docx)
        public long? ResignationLetterFileSize { get; set; } // File size in bytes
        public DateTime? ResignationLetterUploadDate { get; set; } // When the file was uploaded
        [MaxLength(50)]
        public ResignationStatus? Status { get; set; } = ResignationStatus.Pending;
        public bool CancelRequested { get; set; } = false;
        [MaxLength(500)]
        public string? RejectionReason { get; set; }
        public string? UpdateMessage { get; set; }
        public bool AllowEdit { get; set; } = false;
        public int SchoolId { get; set; } = 0;
    }
}
