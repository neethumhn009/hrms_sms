using HRMS.Entity.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SMSystem.Entity.ModelDTO.PunchDTO
{
    public class PunchResponseDto
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public DateTime? FirstClockInTime { get; set; }
        public DateTime? FirstClockOutTime { get; set; }
        public DateTime? SecondClockInTime { get; set; }
        public DateTime? SecondClockOutTime { get; set; }
        public int PunchInCount { get; set; }
        public int PunchOutCount { get; set; }
        public PunchStatus? Status { get; set; }
        public string IpAddress { get; set; }
        public WfhOrWfo? WfhOrWfo { get; set; }
    }
}
