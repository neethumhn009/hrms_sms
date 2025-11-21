// HRMS.Entity/DTO/AssignRule/AssignRuleDto.cs
namespace HRMS.Entity.DTO.AssignRule
{
    public class AssignRuleDto
    {
        public int Id { get; set; }
        public Guid? AdminId { get; set; }
        public Guid? UserId { get; set; }
        public string? EffectiveDate { get; set; }
        public List<LeaveRulesDto> Rules { get; set; } = new();
    }

    public class LeaveRulesDto
    {
        public int RuleId { get; set; }
        public required string RuleName { get; set; }

    }
}