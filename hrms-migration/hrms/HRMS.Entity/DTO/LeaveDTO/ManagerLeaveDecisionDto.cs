using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.LeaveDTO
{
    public class ManagerLeaveDecisionDto
    {
        [Required]
        public bool Approve { get; set; }
        
        public string? Comment { get; set; }
        
        /// <summary>
        /// Required when Approve is false
        /// </summary>
        public string? RejectionReason { get; set; }
    }
}