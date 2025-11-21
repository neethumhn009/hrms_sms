//using System;
//using System.Collections.Generic;

//namespace HRMS.Entity.DTO.LeaveDTO
//{
//    public class LeaveBalanceTableDto
//    {
//        public string LeaveType { get; set; } = string.Empty;
//        public List<string> Months { get; set; } = new();
//        public List<decimal> AppliedLeaves { get; set; } = new();
//        public List<decimal?> PenaltyDeductions { get; set; } = new();
//        public List<decimal> ClosingBalances { get; set; } = new();
//    }
//}
using System;
using System.Collections.Generic;

namespace HRMS.Entity.DTO.LeaveDTO
{
    public class MonthlyLeaveDto
    {
        public int LeaveType { get; set; } = 0;               // <- added: numeric leave type id
        public string Name { get; set; } = string.Empty;
        public List<decimal> CreditedLeaves { get; set; } = new();

        public List<decimal> AppliedLeave { get; set; } = new();
        public List<decimal?> PenaltyDeduction { get; set; } = new();
        public List<decimal> ClosingBalance { get; set; } = new();
    }

    public class LeaveBalanceTableDto
    {
        public List<string> Months { get; set; } = new();
        public List<MonthlyLeaveDto> Leaves { get; set; } = new();
    }
}