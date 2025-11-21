using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    public class SalaryRevisionItem
    {
        public int Id { get; set; }
        public int SalaryRevisionId { get; set; }
        public int ComponentId { get; set; }
        public string ComponentName { get; set; }
        public decimal Amount { get; set; }
        public bool IsManual { get; set; }
        public bool IsAdd { get; set; }
        public bool IsDeduct { get; set; }
        public SalaryRevision SalaryRevision { get; set; }
    }
}
