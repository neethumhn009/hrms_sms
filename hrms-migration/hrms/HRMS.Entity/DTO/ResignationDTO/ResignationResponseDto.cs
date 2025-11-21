using HRMS.Entity.Common.Enum;

namespace HRMS.Entity.DTO.ResignationDTO
{
    public class ResignationResponseDto
    {
        public int Id { get; set; }
        public Guid? UserId { get; set; }
        public DateTime? ResignationDate { get; set; }
        public ResignationReason? Reason { get; set; }
        public DateTime? ActualLastWorkingDay { get; set; }
        public DateTime? LastWorkingDay { get; set; }
        public int? NoticePeriod { get; set; }
        public int? Shortfall { get; set; }
        public string? ResignationLetter { get; set; }
        
        // File-related properties
        public string? ResignationLetterFilePath { get; set; }
        public string? ResignationLetterFileName { get; set; }
        public string? ResignationLetterFileExtension { get; set; }
        public long? ResignationLetterFileSize { get; set; }
        public DateTime? ResignationLetterUploadDate { get; set; }
        public bool HasUploadedFile => !string.IsNullOrEmpty(ResignationLetterFilePath);
        
        public ResignationStatus? Status { get; set; }
        public bool CancelRequested { get; set; }
        public string? RejectionReason { get; set; }
        public string? UpdateMessage { get; set; }
        public bool AllowEdit { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
    }
}


