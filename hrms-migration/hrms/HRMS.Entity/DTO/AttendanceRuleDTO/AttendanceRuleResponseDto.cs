using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.AttendanceRuleDTO
{
    public class AttendanceRuleResponseDto
    {
        public int Id { get; set; }
        public int SchoolId { get; set; }
        public string RuleName { get; set; }
        public string Description { get; set; }

        public TimeSpan? InTime { get; set; }
        public TimeSpan? OutTime { get; set; }

        public bool EnableAnomalyTracking { get; set; }
        public decimal? AnomalyDeductionPerAnomaly { get; set; }
        public decimal? AbsentDeductionPerAbsent { get; set; }
        public TimeSpan? InGracePeriod { get; set; }
        public TimeSpan? OutGracePeriod { get; set; }
        public int? FullHours { get; set; }
        public int? FullMinutes { get; set; }
        public int? HalfHours { get; set; }
        public int? HalfMinutes { get; set; }
        public bool EnableOverTime { get; set; }
    }

}
