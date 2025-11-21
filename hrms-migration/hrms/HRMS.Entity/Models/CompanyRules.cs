using HRMS.Entity.Common.Enum;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("CompanyRules", Schema = "HRMS")]
    public class CompanyRules
    {
        [Key] public int Id { get; set; }
        public int SchoolId { get; set; }
        public Guid AdminId { get; set; }

        [MaxLength(25)] public string LeaveName { get; set; }
        [MaxLength(1000)] public string Description { get; set; }

        public int? Days { get; set; }
        public int? MaximumLeavesAllowedInMonth { get; set; }
        public int? ContinuousLeavesAllowed { get; set; }

        public bool? WeekendsBWLeave { get; set; } = false;
        public bool? HolidaysBWLeave { get; set; } = false;

        public bool CreditableAccrual { get; set; } = false;
        public AccrualFrequency AccrualFrequency { get; set; } = AccrualFrequency.None;
        public AccrualPeriod AccrualPeriod { get; set; } = AccrualPeriod.None;

        public bool? AllowedUnderProbation { get; set; } = false;
        public bool? AllowedUnderNoticePeriod { get; set; } = false;

        public bool? CarryForwardEnabled { get; set; } = false;
        public ApplyLeavesForNextYearTillMonth ApplyLeavesForNextYearTill { get; set; } = ApplyLeavesForNextYearTillMonth.None;
        public bool? LeaveEncashEnabled { get; set; } = false;
        public bool? AllLeaveEncashable { get; set; } = false;
        [MaxLength(100)] public int? MaxLeaveEncashable { get; set; }

        // new leave options
        public bool? DutyLeave { get; set; } = false;
        public bool? LossOfPay { get; set; } = false;
        public bool? CompensatoryLeave { get; set; } = false;
        public decimal? CompensatoryPoint { get; set; } = 0.0m;

    }
}
