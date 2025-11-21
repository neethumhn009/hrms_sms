using System;
using System.Buffers;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HRMS.Entity.Common.Enum;
namespace HRMS.Entity.Models
{
    [Table("SalaryOnHolds", Schema = "HRMS")]

    public class SalaryOnHold
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public string EmpId { get; set; } = string.Empty;
        public Guid AdminId { get; set; }
        public int SchoolId { get; set; }
        public PayAction PayAction { get; set; } // Enum
        public DateTime StartPeriod { get; set; }
    }
}
