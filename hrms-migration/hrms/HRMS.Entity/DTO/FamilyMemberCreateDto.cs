using System;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO
{
    public class FamilyMemberCreateDto
    {
        [Required(ErrorMessage = "User ID is required")]
        public Guid UserId { get; set; }
        
        [Required(ErrorMessage = "Name is required")]
        [StringLength(150, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 150 characters")]
        [RegularExpression(@"^[A-Za-z\s\.]+$", ErrorMessage = "Name can only contain letters, spaces, and periods")]
        public string Name { get; set; }
        
        [Required(ErrorMessage = "Relationship is required")]
        public string Relationship { get; set; }
        
        public DateOnly? DateOfBirth { get; set; }
        
        public bool IsDependent { get; set; }
    }
}