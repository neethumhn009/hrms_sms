using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.PenaltyLogDTO
{
    public class PenaltyLogUpdateDto
    {
        [StringLength(50, ErrorMessage = "Anomaly Type cannot exceed 50 characters")]
        public string? AnomalyType { get; set; }
        
        [StringLength(50, ErrorMessage = "Penalty Type cannot exceed 50 characters")]
        public string? PenaltyType { get; set; }
        
        [StringLength(50, ErrorMessage = "Leave Type cannot exceed 50 characters")]
        public string? LeaveType { get; set; }
        
        [StringLength(50, ErrorMessage = "Deduction cannot exceed 50 characters")]
        public string? Deduction { get; set; }
        
        [StringLength(50, ErrorMessage = "Month cannot exceed 50 characters")]
        public string? Month { get; set; }
    }
}
