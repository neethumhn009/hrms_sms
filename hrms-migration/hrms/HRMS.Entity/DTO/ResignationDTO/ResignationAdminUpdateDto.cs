using HRMS.Entity.Common.Enum;
using Microsoft.AspNetCore.Http;

namespace HRMS.Entity.DTO.ResignationDTO
{
    public class ResignationAdminUpdateDto
    {
        public DateTime? ResignationDate { get; set; }
        public ResignationReason? Reason { get; set; }
        public DateTime? ActualLastWorkingDay { get; set; }
        public DateTime? LastWorkingDay { get; set; }
        public int? NoticePeriod { get; set; }
        public int? Shortfall { get; set; }
        public string? ResignationLetter { get; set; }
        public string? UpdateMessage { get; set; } = "Please update your reason or last working day.";
        
        // File upload for admin updates
        public IFormFile? ResignationLetterFile { get; set; }
        
        // Flag to indicate if the existing file should be removed
        public bool RemoveExistingFile { get; set; } = false;
    }
}
