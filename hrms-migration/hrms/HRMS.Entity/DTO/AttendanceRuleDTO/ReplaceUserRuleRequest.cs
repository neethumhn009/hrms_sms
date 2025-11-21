using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.AttendanceRuleDTO
{
    public class ReplaceUserRuleRequest
    {
        [Required]
        public Guid UserId { get; set; }
        
        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "NewAttendanceRuleId must be greater than 0")]
        public int NewAttendanceRuleId { get; set; }
        
        public DateTime? EffectiveDate { get; set; }
    }
}