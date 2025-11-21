using HRMS.Entity.Common.Enum;
using System;

namespace HRMS.Entity.DTO
{
    public class EducationalQualificationDto
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public QualificationType Qualification { get; set; }
        public string? Specialization { get; set; }
        public string Institution { get; set; }
        public DateOnly? CompletionDate { get; set; }
        public decimal? Percentage { get; set; }
        public bool IsVerified { get; set; }
        public DateTime? VerifiedDate { get; set; }
        public Guid? VerifiedByAdminId { get; set; }
    }
}