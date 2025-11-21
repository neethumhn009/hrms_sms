using HRMS.Entity.Models;
using Newtonsoft.Json;
using System.Text.Json.Serialization;

namespace HRMS.Entity.DTO.PunchLogDTO
{
    public class DailyLogResponseDto
    {
        public DateTime Date { get; set; }
        public List<DailyLogItemDto> Items { get; set; } = new();
    }

    public class DailyLogItemDto
    {
        public int PunchId { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        [System.Text.Json.Serialization.JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Guid? UserId { get; set; }
        public string? UserName { get; set; }
        public string? EmployeeId { get; set; }
        public DateTime Date { get; set; }
        public string? Status { get; set; }
        public DateTime? InTime { get; set; }
        public DateTime? OutTime { get; set; }
        public string? WorkDuration { get; set; }
        public string? BreakDuration { get; set; }
        public string? OvertimeDuration { get; set; }
        public int Breaks { get; set; }
        public string? Department { get; set; }
        public string? Location { get; set; }
        public int? Outstanding { get; set; }
        public bool? IsApproved { get; set; }
        public bool? IsRequested { get; set; }
        public bool IsPenaltyReverted { get; set; }
        public bool? IsRejected { get; set; }
        public WfhOrWfo? WfhOrWfo { get; set; }
        public string? Anomaly { get; set; }

    }
}
