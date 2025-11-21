using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("UserEmergencyContact",Schema ="HRMS")]
    public class UserEmergencyContact
    {
        [Key]
        public int Id { get; set; }                    
        [Required]
        public Guid UserId { get; set; }                 

        [Required, MaxLength(150)]
        public string Name { get; set; }                 

        [Required, MaxLength(50)]
        public string Relationship { get; set; }         

        [Required, MaxLength(25)]
        public string PhoneNumber { get; set; }           

        [MaxLength(25)]
        public string? AlternatePhoneNumber { get; set; } 

        public bool IsPrimary { get; set; } = true;       
    }
}
