using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("VerificationStatus",Schema ="HRMS")]
    public class VerificationStatus
    {

        [Key]
        public int Id { get; set; }
        public required Guid UserId { get; set; }
        public required string FieldName { get; set; } // e.g., "FirstName", "AadhaarNumber"
        public bool IsVerified { get; set; } = false;
        public Guid? VerifiedByAdminId { get; set; }
        public DateTime VerifiedDate { get; set; } = DateTime.UtcNow;
    }
}