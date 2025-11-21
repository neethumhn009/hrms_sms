using System.ComponentModel.DataAnnotations;
using HRMS.Entity.Common.Enum;
using HRMS.Entity.Common.Validation;
using Microsoft.AspNetCore.Http;

namespace HRMS.Entity.DTO.ResignationDTO
{
    public class ResignationCreateDto
    {
        [Required(ErrorMessage = "User ID is required")]
        public required Guid UserId { get; set; }
        
        [Required(ErrorMessage = "Resignation date is required")]
        [DateRangeValidation(2, 1, ErrorMessage = "Resignation date must be within reasonable range (not more than 2 years in past or 1 year in future)")]
        [ResignationDateSequence]
        public required DateTime ResignationDate { get; set; }
        
        [Required(ErrorMessage = "Resignation reason is required")]
        public required ResignationReason Reason { get; set; }
        
        [Required(ErrorMessage = "Actual last working day is required")]
        [DateRangeValidation(2, 1, ErrorMessage = "Actual last working day must be within reasonable range")]
        [ResignationDateSequence]
        public required DateTime ActualLastWorkingDay { get; set; }
        
        [Required(ErrorMessage = "Last working day is required")]
        [DateRangeValidation(2, 1, ErrorMessage = "Last working day must be within reasonable range")]
        [ResignationDateSequence]
        public required DateTime LastWorkingDay { get; set; }
        
        [Required(ErrorMessage = "Notice period is required")]
        [Range(0, 365, ErrorMessage = "Notice period must be between 0 and 365 days")]
        public required int NoticePeriod { get; set; }
        
        [Range(0, 365, ErrorMessage = "Shortfall must be between 0 and 365 days")]
        [ShortfallValidation]
        public int? Shortfall { get; set; }
        
        [StringLength(5000, MinimumLength = 10, ErrorMessage = "Resignation letter must be between 10 and 5000 characters")]
        public string? ResignationLetter { get; set; }
        
        // File upload for resignation letter (PDF, DOC, DOCX)
        public IFormFile? ResignationLetterFile { get; set; }
        
        [Required(ErrorMessage = "School ID is required")]
        [Range(1, int.MaxValue, ErrorMessage = "School ID must be a positive number")]
        public required int SchoolId { get; set; }
    }
}
