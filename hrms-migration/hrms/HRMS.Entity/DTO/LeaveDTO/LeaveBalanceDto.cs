using System;

namespace HRMS.Entity.DTO.LeaveDTO
{
    public class LeaveBalanceDto
    {
        // e.g. "Casual Leave", "Maternity Leave", "Optional Holiday"
        public string LeaveType { get; set; } = string.Empty;

        // Total assigned under policy (can be 0)
        public float Assigned { get; set; }

        // Total used (sum of approved days)
        public float Used { get; set; }

        // Computed balance (Assigned - Used)
        public float Balance => Assigned - Used;
    }
}