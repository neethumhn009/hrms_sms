using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("SalaryComponents", Schema = "HRMS")]
    public class SalaryComponent
    {
        [Key] public int Id { get; set; }
        public Guid? AdminId { get; set; }
        public int SchoolId { get; set; }

        [MaxLength(50)]
        public string? ComponentName { get; set; }

        [MaxLength(200)]
        public string? Description { get; set; }

        [ForeignKey("ParentComponentNameId")]
        public int? ParentComponentNameId { get; set; }
        public virtual SalaryComponent? ParentComponentName { get; set; }
        public float? Percent { get; set; }
        public bool IsAdd { get; set; }     // true for additions (Basic, HRA, etc.)
        public bool IsDeduct { get; set; }  // true for deductions (EPF, ESI, Insurance)
        public bool IsNet { get; set; }     // true only for the “Net Salary” component (system-created)
    }
}