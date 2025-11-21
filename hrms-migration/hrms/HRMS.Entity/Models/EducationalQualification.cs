using HRMS.Entity.Common.Enum;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("EducationalQualifications", Schema ="HRMS")]
    public class EducationalQualification
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public Guid UserId { get; set; }

        [Required, MaxLength(100)]
        public QualificationType Qualification { get; set; }         

        [MaxLength(100)]
        public string Specialization { get; set; }  

        [Required, MaxLength(200)]
        public string Institution { get; set; }    
        public DateOnly? CompletionDate { get; set; }

        [Range(0, 100)]
        public decimal? Percentage { get; set; }

    }
}