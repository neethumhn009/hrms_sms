using System;
using System.Collections.Generic;

namespace HRMS.Entity.DTO.LeaveDTO
{
    public class LeaveSummaryDto
    {
        public Guid UserId { get; set; }
        public List<LeaveTypeSummaryDto> LeaveTypes { get; set; } = new();
    }
}
