using System.ComponentModel.DataAnnotations;
using System;

namespace HRMS.Entity.DTO
{
    public class EmergencyContactCreateDto
    {
        public Guid UserId { get; set; }
        
        [Required(ErrorMessage = "Name is required.")]
        public string Name { get; set; }
        
        public string Relationship { get; set; }
        
        [Required(ErrorMessage = "Phone number is required.")]
        public string PhoneNumber { get; set; }
        
        public string? AlternatePhoneNumber { get; set; }
        
        public bool IsPrimary { get; set; } = true;
    }
}