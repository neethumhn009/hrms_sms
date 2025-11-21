using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.AssignRule
{
    public class CreateAssignRuleDto
    {
        [Required]public int SchoolId { get; set; }
        [Required] public Guid AdminId { get; set; }
        [Required] public Guid UserId { get; set; }
        [Required] public string EffectiveDate { get; set; } = default!;
        [Required] public List<int> RuleIds { get; set; } = new();
    }
}