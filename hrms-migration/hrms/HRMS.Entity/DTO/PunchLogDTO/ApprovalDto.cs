using HRMS.Entity.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.PunchLogDTO
{
    public class ApprovalDto
    {
        public int PunchId { get; set; } = default!;   // was int → string
        public DateTime Date { get; set; }
        public Guid UserId { get; set; }
        public string? UserName { get; set; }
        public string? EmployeeId { get; set; }
        public string? ManagerName { get; set; }
        public string? DesignationName { get; set; }
        public string? Status { get; set; }

        public DateTime? InTime { get; set; }             // first in
        public DateTime? OutTime { get; set; }            // second out (else first out)
        public string? Location { get; set; }
        public string WorkDuration { get; set; } = "00:00:00";
        public string BreakDuration { get; set; } = "00:00:00";
        public string OvertimeDuration { get; set; } = "00:00:00";

        public int Breaks { get; set; }
        public bool IsApproved { get; set; }
        public bool IsRequested { get; set; }
        public bool IsPenaltyReverted { get; set; }
        public string? Department { get; set; }
        public bool IsRejected { get; set; }
        public int? Outstanding { get; set; }
        public WfhOrWfo? WfhOrWfo { get; set; }
        public string? Anomaly { get; set; }
    }
    public class ApprovalResponseDto
    {
        public List<ApprovalDto> Items { get; set; } = new();
        public int? Page { get; set; }
        public int? PageSize { get; set; }
        public int? Total { get; set; }                    // optional total count
    }
}
