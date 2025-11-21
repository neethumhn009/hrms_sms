using HRMS.Entity.Common.Enum;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.SalaryOnHoldDTO
{
    public class CreateSalaryOnHoldDto
    {
        public Guid AdminId { get; set; }       // NEW: must be hrms_admin
        public int SchoolId { get; set; }       // NEW: scope
        public Guid UserId { get; set; }        // affected user
        public PayAction PayAction { get; set; }
        public DateTime StartPeriod { get; set; }
    }
}
