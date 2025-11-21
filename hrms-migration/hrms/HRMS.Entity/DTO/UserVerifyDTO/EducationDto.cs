namespace HRMS.Entity.DTO.UserVerifyDTO
{
    public class EducationDto
    {
        public string? Qualification { get; set; }
        public string? Specialization { get; set; }
        public string? Institution { get; set; }
        public DateTime? CompletionDate { get; set; }
        public decimal? Percentage { get; set; }
    }
}
