using System;

namespace HRMS.Entity.DTO.LeaveDTO
{
    public class LeaveTypeSummaryDto
    {
        public string LeaveName { get; set; } = string.Empty;
        public decimal CreditedLeaves { get; set; }
        public decimal TotalLeaves { get; set; }
        public decimal AppliedLeaves { get; set; }
        public decimal PenaltyDeduction { get; set; }
        public decimal LeaveBalance { get; set; }
        public DateTime? EffectiveDate { get; set; }
    }
}