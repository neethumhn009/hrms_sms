using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("StaffLeaves", Schema = "HRMS")]
    public class StaffLeave
    {
        [Key]
        public int Id { get; set; }

        [Column("LeaveType")]
        public int? LeaveType { get; set; }

        public int? LeaveNameId { get; set; }
        [ForeignKey("LeaveNameId")]
        public virtual AssignRule? LeaveName { get; set; }
        public DateTime? StrtDate { get; set; }
        [MaxLength(50)]
        public SelectHalf? SelectHalf1 { get; set; }
        public DateTime? EndDate { get; set; }
        [MaxLength(50)]
        public SelectHalf? SelectHalf2 { get; set; }
        [MaxLength(1500)]
        public string? Reason { get; set; }
        public DateTime? AppliedOn { get; set; }
        [MaxLength(50)]
        public string? Status { get; set; }
        public float? Days { get; set; }
        public bool CancelRequested { get; set; } = false;
        public Guid? UserId { get; set; }

        [MaxLength(100)]
        public string? RejectionReason { get; set; }
        public bool Rejected { get; set; } = false;
        [MaxLength(50)]
        public string? UserEmail { get; set; }
        [MaxLength(50)]
        public string? Username { get; set; }
        public Guid? AdminId { get; set; }
        
        // Manager approval fields
        public Guid? ManagerId { get; set; }
        
        [MaxLength(500)]
        public string? ManagerComment { get; set; }
        
        public DateTime? ManagerDecisionDate { get; set; }
        
        // New dual approval fields
        [MaxLength(50)]
        public string? ManagerApprovalStatus { get; set; } // "Pending", "Approved", "Rejected"
        
        [MaxLength(50)]
        public string? AdminApprovalStatus { get; set; } // "Pending", "Approved", "Rejected"
        
        [MaxLength(500)]
        public string? AdminComment { get; set; }
        
        public DateTime? AdminDecisionDate { get; set; }
        
        [MaxLength(100)]
        public string? AdminRejectionReason { get; set; }
        
        [MaxLength(100)]
        public string? ManagerRejectionReason { get; set; }

        public Guid? ApprovedByManagerId { get; set; }

        public int? PunchDataId { get; set; }
        [ForeignKey("PunchDataId")]
        public virtual Punch? PunchData { get; set; }
        public DateTime? CreatedDate { get; set; }
        
        public enum SelectHalf
        {
            FirstHalf,
            SecondHalf
        }
    }
}