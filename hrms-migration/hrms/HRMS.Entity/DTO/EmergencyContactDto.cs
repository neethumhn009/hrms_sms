using System;

namespace HRMS.Entity.DTO
{
    public class EmergencyContactDto
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public string Name { get; set; }
        public string Relationship { get; set; }
        public string PhoneNumber { get; set; }
        public string? AlternatePhoneNumber { get; set; }
        public bool IsPrimary { get; set; }
    }
}