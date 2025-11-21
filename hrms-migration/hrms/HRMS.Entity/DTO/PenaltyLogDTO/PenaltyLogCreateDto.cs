using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.PenaltyLogDTO
{
    public class PenaltyLogCreateDto
    {
        public Guid? UserId { get; set; }
        public int? PunchId { get; set; }
        public string? AnomalyType { get; set; }
        public string? PenaltyType { get; set; }
        public string? LeaveType { get; set; }
        public string? Deduction { get; set; }
        public string? Month { get; set; }
    }
}
