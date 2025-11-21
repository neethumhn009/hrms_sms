using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("FamilyMembers", Schema = "HRMS")]
    public class FamilyMember
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public Guid UserId { get; set; }
        [Required, MaxLength(150)]
        public string Name { get; set; }
        [Required, MaxLength(50)]
        public string Relationship { get; set; }
        public DateOnly? DateOfBirth { get; set; }

        public bool IsDependent { get; set; }
    }
}