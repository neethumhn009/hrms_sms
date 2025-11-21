using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.AttendanceRuleDTO
{
    public class ValidateAssignmentRequest
    {
        [Required]
        public Guid UserId { get; set; }
        
        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "AttendanceRuleId must be greater than 0")]
        public int AttendanceRuleId { get; set; }
    }
}