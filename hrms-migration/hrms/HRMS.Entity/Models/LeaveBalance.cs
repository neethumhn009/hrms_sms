using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("LeaveBalance", Schema = "HRMS")]
    public class LeaveBalance
    {
        public Guid UserId { get; set; }

        // UI "ID" / employee code (e.g. "100106")
        public string EmployeeCode { get; set; } = string.Empty;

        // UI employee name
        public string EmployeeName { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string MiddleName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        // Department and location display strings
        public string Department { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;

        // Fixed columns shown in your UI - nullable so you can represent "N/A" or "Invalid Number"
        public float? OptionalHoliday { get; set; }
        public float? MaternityLeave { get; set; }
        public float? CasualLeave { get; set; }
        public float? LossOfPay { get; set; }
        public float? CompOff { get; set; }
        public int LeaveType { get; set; }
        // Total assigned under policy (can be 0)
        public float Assigned { get; set; }

        // Total used (sum of approved days)
        public float Used { get; set; }

        // Computed balance (Assigned - Used)
        public float Balance => Assigned - Used;
    }
}
