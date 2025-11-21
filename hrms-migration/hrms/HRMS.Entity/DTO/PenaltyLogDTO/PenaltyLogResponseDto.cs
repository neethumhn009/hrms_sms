using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.PenaltyLogDTO
{
    public class PenaltyLogResponseDto
    {
        public int Id { get; set; }
        public Guid? UserId { get; set; }
        
        // 🔥 MODIFIED: Separate name fields instead of combined UserName
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        
        public string? EmployeeId { get; set; }
        public int? PunchId { get; set; }
        public string? AnomalyType { get; set; }
        public string? PenaltyType { get; set; }
        public string? LeaveType { get; set; }
        public string? Deduction { get; set; }
        public string? Month { get; set; }
        public bool IsPenaltyReverted { get; set; }
        public bool IsApproved { get; set; }
        public bool IsRejected { get; set; }
        public DateTime? IsApplied { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
