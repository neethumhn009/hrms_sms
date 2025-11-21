using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO
{
    public class AttendanceRuleRequestDto
    {
        [Required]
        public int SchoolId { get; set; }
        [Required]
        public Guid AdminId { get; set; }
        [Required]
        public string RuleName { get; set; }
        [Required]
        public string Description { get; set; }
        public TimeSpan? InTime { get; set; }
        public TimeSpan? OutTime { get; set; }
        public bool EnableAnomalyTracking { get; set; } = true;

        [Range(0.01, 5.00, ErrorMessage = "Anomaly DeductionPerAnomaly must be between 0.01 and 5.00")]
        public decimal? AnomalyDeductionPerAnomaly { get; set; }

        [Range(0.01, 5.00, ErrorMessage = "absentDeductionPerAbsent must be between 0.01 and 5.00")]
        public decimal? AbsentDeductionPerAbsent { get; set; }
        public TimeSpan? InGracePeriod { get; set; }
        public TimeSpan? OutGracePeriod { get; set; }
        public int? FullHours { get; set; }
        public int? FullMinutes { get; set; }
        public int? HalfHours { get; set; }
        public int? HalfMinutes { get; set; }
        public bool EnableOverTime { get; set; } = false;

    }

}

