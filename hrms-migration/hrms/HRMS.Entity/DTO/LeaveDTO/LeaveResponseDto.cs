using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using static HRMS.Entity.Models.StaffLeave;

namespace HRMS.Entity.DTO.LeaveDTO
{
    public class LeaveResponseDto
    {
        public int Id { get; set; }
        public int? LeaveType { get; set; }
        public DateTime? StartDate { get; set; }
        public SelectHalf? SelectHalf1 { get; set; }
        public DateTime? EndDate { get; set; }
        public SelectHalf? SelectHalf2 { get; set; }
        public string? Reason { get; set; }
        public DateTime? AppliedOn { get; set; }
        public string? Status { get; set; }
        //public float? Days { get; set; }
        public bool CancelRequested { get; set; }
        public Guid? UserId { get; set; }
        public string? Username { get; set; }
        // ADDED: readable employee display name for UI
        public string? EmployeeName { get; set; }

        public Guid? ApprovedByManagerId { get; set; }
        public string? ApprovedByManagerName { get; set; }

        public Guid? AdminId { get; set; }
        public string? AdminName { get; set; }

        // ADDED: readable leave type name for UI (CompanyRules.LeaveName)
        public string? LeaveTypeName { get; set; }
        // ADDED: number of leave days (maps to StaffLeave.Days)
        public float? Days { get; set; }
        // Ensure JSON property is "employeeId" so API responses look like: "employeeId": "1154"
        [JsonPropertyName("employeeId")]
        public string? EmpId { get; set; }


    }
}