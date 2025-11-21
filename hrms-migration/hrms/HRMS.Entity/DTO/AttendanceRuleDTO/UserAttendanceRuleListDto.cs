namespace HRMS.Entity.DTO.AttendanceRuleDTO
{
    public class UserAttendanceRuleListDto
    {
        public Guid UserId { get; set; }
        public string? EmployeeId { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public int? DepartmentId { get; set; }
        public string? Department { get; set; }
        public int? DesignationId { get; set; }
        public string? Designation { get; set; }
        public int? SchoolId { get; set; }

        public List<AssignedAttendanceRuleDto>? Rules { get; set; }
    }

    public class AssignedAttendanceRuleDto
    {
        public int RuleId { get; set; }
        public string? RuleName { get; set; }
        public DateTime? EffectiveDate { get; set; }
    }
}