using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("Reimbursements", Schema = "HRMS")]
    public class Reimbursement
    {
        [Key]
        public int Id { get; set; }
        public int SchoolId { get; set; }
        public Guid UserId { get; set; }
        [MaxLength(50)]
        public string? Component { get; set; }
        public decimal DeclaredAmount { get; set; }
        [MaxLength(255)]
        public string? DocumentPath { get; set; }
        public string? Comment { get; set; }
        public ReimbursementStatus? Status { get; set; } = ReimbursementStatus.Pending;
        public DateTime CreatedDate { get; set; }
        public Guid ApprovedBy { get; set; }
        public Guid RejectedBy { get; set; }
    }
    public enum ReimbursementStatus
    {
        Pending,
        Approved,
        Rejected
    }
}

