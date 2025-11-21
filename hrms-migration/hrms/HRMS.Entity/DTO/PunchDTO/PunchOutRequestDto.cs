using HRMS.Entity.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SMSystem.Entity.ModelDTO.PunchDTO
{
    public class PunchOutRequestDto
    {
        public Guid UserId { get; set; }
        public WfhOrWfo WfhOrWfo { get; set; }
    }
}
