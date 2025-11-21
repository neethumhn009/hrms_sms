using HRMS.Entity.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.PunchDTO
{
    public class PunchResultDto
    {
        public PunchStatus Status { get; set; }
        public bool InTimeAnomaly { get; set; }
        public bool OutTimeAnomaly { get; set; }
        public bool WorkDurationAnomaly { get; set; }
        public string? StatusReason { get; set; }
        public TimeSpan? ActualWorkDuration { get; set; }
        public TimeSpan? RequiredWorkDuration { get; set; }
        public int? Outstanding { get; set; }

    }
}
