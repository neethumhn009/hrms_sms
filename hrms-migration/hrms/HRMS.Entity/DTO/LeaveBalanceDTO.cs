namespace HRMS.API.DTOs
{
    public class LeaveBalanceDto
    {
        public Guid UserId { get; set; }
        public string EmpId { get; set; }
        public string EmployeeName { get; set; }
        public string Department { get; set; }
        public string Location { get; set; }
        public Dictionary<string, decimal> LeaveBalances { get; set; } = new();
    }
}