using HRMS.Entity.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SMSystem.Entity.ModelDTO.PunchDTO
{
    public class PunchUpdateDto
    {
        public int Id { get; set; }

        public TimeSpan? FirstClockInTime { get; set; }
        public TimeSpan? FirstClockOutTime { get; set; }
        public TimeSpan? SecondClockInTime { get; set; }
        public TimeSpan? SecondClockOutTime { get; set; }

        public bool IsFirstClockedIn { get; set; }
        public bool IsFirstClockedOut { get; set; }
        public bool IsSecondClockedIn { get; set; }
        public bool IsSecondClockedOut { get; set; }

        public TimeSpan? BreakDuration { get; set; }
        public TimeSpan? WorkDuration { get; set; }
        public TimeSpan? Overtime { get; set; }

        public int PunchInCount { get; set; }
        public int PunchOutCount { get; set; }

        public int LastPunchType { get; set; }
        public int? BreakCount { get; set; }

        public bool InTimeAnomaly { get; set; }
        public bool OutTimeAnomaly { get; set; }
        public bool WorkDurationAnomaly { get; set; }

        public bool IsRequested { get; set; }
        public bool IsApproved { get; set; }
        public bool IsRejected { get; set; }
        public bool IsPenaltyReverted { get; set; }
        public bool IsCompoffReverted { get; set; }
        public bool IsPenalty { get; set; }

        public WfhOrWfo WfhOrWfo { get; set; }
    }
}
