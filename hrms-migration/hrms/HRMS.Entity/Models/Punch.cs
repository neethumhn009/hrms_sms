using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("Punchs", Schema = "HRMS")]
    public class Punch
    {
        [Key]
        public int Id { get; set; }

        //[ForeignKey("User")]
        public Guid UserId { get; set; }
        public int? SchoolId { get; set; }
        public DateTime? FirstClockInTime { get; set; }
        public DateTime? FirstClockOutTime { get; set; }
        public DateTime? SecondClockInTime { get; set; }
        public DateTime? SecondClockOutTime { get; set; }
        public DateOnly AttendanceDate { get; set; }
        public bool IsFirstClockedIn { get; set; } = false;
        public bool IsFirstClockedOut { get; set; } = false;
        public bool IsSecondClockedIn { get; set; } = false;
        public bool IsSecondClockedOut { get; set; } = false;

        public TimeSpan? BreakDuration { get; set; } = TimeSpan.Zero;
        public TimeSpan? WorkDuration { get; set; } = TimeSpan.Zero;
        public TimeSpan? Overtime { get; set; } = TimeSpan.Zero;

        public int PunchInCount { get; set; } = 0;
        public int PunchOutCount { get; set; } = 0;

        public bool IsShiftOne { get; set; } = false;
        public bool IsShiftTwo { get; set; } = false;

        public int LastPunchType { get; set; } = 1;

        [Column(TypeName = "varchar(45)")]
        public string IpAddress { get; set; } = "12.0.0.1";
        public string? Location { get; set; }
        public int? BreakCount { get; set; } = 0;

        public PunchStatus? Status { get; set; }

        public bool InTimeAnomaly { get; set; } = false;
        public bool OutTimeAnomaly { get; set; } = false;
        public bool WorkDurationAnomaly { get; set; } = false;

        public bool IsWeekWork { get; set; } = false;
        public bool IsHolidayWork { get; set; } = false;

        public bool IsRequested { get; set; } = false;
        public DateTime? IsApplied { get; set; }
        public bool IsApproved { get; set; } = false;
        public bool IsRejected { get; set; } = false;
        public bool IsPenaltyReverted { get; set; } = false;
        public bool IsCompoffReverted { get; set; } = false;
        public bool IsPenalty { get; set; } = false;
        public WfhOrWfo? WfhOrWfo { get; set; }
        public int? Outstanding { get; set; }

    }
    public enum PunchStatus
    {
        P,  // Present
        A,  // Absent
        L,  // Leave
        WO, // Weekly Off
        H,  // Holiday
        HL, // Half day leave
        AN, // Anomaly
        AC  // Auto Clock-out
    }
    public enum WfhOrWfo
    {
        WorkFromHome,
        WorkFromOffice
    }
}
