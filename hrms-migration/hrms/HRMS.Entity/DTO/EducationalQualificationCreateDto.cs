using HRMS.Entity.Common.Enum;
using System;

namespace HRMS.Entity.DTO
{
    public class EducationalQualificationCreateDto
    {
        public Guid UserId { get; set; }
        public QualificationType Qualification { get; set; }
        public string? Specialization { get; set; }
        public string Institution { get; set; }
        public DateOnly? CompletionDate { get; set; }
        public decimal? Percentage { get; set; }
    }
}