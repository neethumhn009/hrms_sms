using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("AttendanceRules", Schema = "HRMS")]
    public class AttendanceRule
    {
        [Key]
        public int Id { get; set; }
        [Required]
        public int SchoolId { get; set; }
        [Required]
        public Guid AdminId { get; set; }
        [Required]
        [StringLength(200)]
        public string RuleName { get; set; }
        [MaxLength(300)]
        public string Description { get; set; }
        public TimeSpan? InTime { get; set; }
        public TimeSpan? OutTime { get; set; }
        public bool EnableAnomalyTracking { get; set; } = true;

        [Column(TypeName = "decimal(5,2)")]
        public decimal? AnomalyDeductionPerAnomaly { get; set; }  // e.g., 0.25, 0.5, 0.75, 1, 2
        [Column(TypeName = "decimal(5,2)")]
        public decimal? AbsentDeductionPerAbsent { get; set; } // required, admin-set (e.g., 0.25..2.00)
        public TimeSpan? InGracePeriod { get; set; }
        public TimeSpan? OutGracePeriod { get; set; }
        public int? FullHours { get; set; }
        public int? FullMinutes { get; set; }
        public int? HalfHours { get; set; }
        public int? HalfMinutes { get; set; }
        public bool EnableOverTime { get; set; } = false;

    }
}
