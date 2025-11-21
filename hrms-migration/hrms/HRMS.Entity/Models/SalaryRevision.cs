using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    public class SalaryRevision
    {
        public int Id { get; set; }
        public int SchoolId { get; set; }
        public Guid UserId { get; set; }
        public int AssignmentId { get; set; }
        public decimal GrossSalary { get; set; }
        public DateTime EffectiveDate { get; set; } = DateTime.UtcNow;
        public ICollection<SalaryRevisionItem> Items { get; set; } = new List<SalaryRevisionItem>();
    }
}
