using System;
using System.Collections.Generic;

namespace HRMS.Entity.DTO.LeaveDTO
{
    public class LeaveBalanceRowDto
    {
        // Server-side lookup id (keep Guid)
        public Guid UserId { get; set; }
        
        // UI "ID" / employee code (e.g. "100106")
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeId { get; set; } = string.Empty;
        // UI employee name
        public string EmployeeName { get; set; } = string.Empty;

        // Department and location display strings
        public string Department { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;

        // Fixed columns shown in your UI - nullable so you can represent "N/A" or "Invalid Number"
        public float? OptionalHoliday { get; set; }
        public float? MaternityLeave { get; set; }
        public float? CasualLeave { get; set; }
        public float? LossOfPay { get; set; }
        public float? CompOff { get; set; }

        // Optional: dynamic per-leave-type balances (use when leave types are not fixed)
        public IEnumerable<LeaveBalanceDto>? PerLeaveBalances { get; set; }
    }
}