using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.SalaryRevisionDTO
{
    public class SalaryRevisionItemDto
    {
        public int ComponentId { get; set; }
        public string ComponentName { get; set; }
        public decimal Amount { get; set; }
        public bool IsManual { get; set; }
    }

}
