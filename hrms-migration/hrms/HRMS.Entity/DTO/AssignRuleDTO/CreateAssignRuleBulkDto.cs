using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.AssignRule
{
    public class CreateAssignRuleBulkDto
    {
        [Required] public int SchoolId { get; set; }
        [Required] public Guid AdminId { get; set; }
        [Required] public List<Guid> UserIds { get; set; } = new();
        [Required] public string EffectiveDate { get; set; } = default!;
        [Required] public List<int> RuleIds { get; set; } = new();
    }
}