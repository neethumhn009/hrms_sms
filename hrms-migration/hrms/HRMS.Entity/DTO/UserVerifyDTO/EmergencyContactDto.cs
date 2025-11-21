namespace HRMS.Entity.DTO.UserVerifyDTO
{
    public class EmergencyContactDto
    {
        public string? Name { get; set; }
        public string? Relationship { get; set; }
        public string? PhoneNumber { get; set; }
        public string? AlternatePhoneNumber { get; set; }
        public bool IsPrimary { get; set; }
    }
}
