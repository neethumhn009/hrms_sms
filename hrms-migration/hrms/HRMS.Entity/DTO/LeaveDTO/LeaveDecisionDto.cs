using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.LeaveDTO
{
    public class LeaveDecisionDto
    {
        public bool Approve { get; set; }
        public  bool Revert { get; set; }
        public string? RejectionReason { get; set; }
    }
}
