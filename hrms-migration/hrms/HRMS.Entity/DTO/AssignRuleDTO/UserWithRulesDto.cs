// HRMS.Entity/DTO/AssignRule/UserWithRulesDto.cs
namespace HRMS.Entity.DTO.AssignRule
{
    /// <summary>
    /// For the grid: list users + the rules currently applied (latest assignment)
    /// </summary>
    public class UserWithRulesDto
    {
        public Guid Id { get; set; }
        public string? EmpId { get; set; }
        public string? Name { get; set; }
        public string? Department { get; set; }
        public List<string> RulesApplied { get; set; } = new();
    }
}