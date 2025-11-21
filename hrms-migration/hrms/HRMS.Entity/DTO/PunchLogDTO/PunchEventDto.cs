using HRMS.Entity.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.PunchLogDTO
{
    public class PunchEventDto
    {
        public string TimeType { get; set; } = "";      // "in" | "out"
        public DateTime? Time { get; set; }             // absolute timestamp
        public string Type { get; set; } = "";          // "In Time" | "Out Time"
        public string IpAddress { get; set; } = "";
    }

    public class DailyLogDto
    {
        public DateTime Date { get; set; }

        // Rule (original/expected) times for the day
        public DateTime? OrgInTime { get; set; }
        public DateTime? OrgOutTime { get; set; }

        public List<PunchEventDto> CustomPunchLogs { get; set; } = new();

        // Durations (as ISO 8601 timespans text, e.g. "08:15:00")
        public string BreakDuration { get; set; } = "--";
        public string WorkDuration { get; set; } = "--";
        public string OvertimeDuration { get; set; } = "--";
        public string? WfhOrWfo { get; set; }
        public string? Status { get; set; }             // enum name of PunchStatus
        public List<string> AnomalyTypes { get; set; } = new();
    }
}
