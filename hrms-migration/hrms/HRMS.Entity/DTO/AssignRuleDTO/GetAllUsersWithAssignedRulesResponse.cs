using HRMS.Entity.DTO.AssignRule;

namespace HRMS.Entity.DTO.AssignRuleDTO
{
    public class GetAllUsersWithAssignedRulesResponse
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public string? EmployeeId { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public string? Department { get; set; }
        public string? Designation { get; set; }
        public List<LeaveRulesDto>? Rules { get; set; }
    }
}