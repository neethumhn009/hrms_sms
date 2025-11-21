using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace HRMS.Entity.Models
{
    [Table("SalaryStructureItems", Schema = "HRMS")]
    public class SalaryStructureItem
    {
        [Key] public int Id { get; set; }

        public int StructureId { get; set; }
        [ForeignKey(nameof(StructureId))]
        public virtual SalaryStructure Structure { get; set; } = default!;

        public int ComponentId { get; set; }
        [ForeignKey(nameof(ComponentId))]
        public virtual SalaryComponent Component { get; set; } = default!;

        // Final amount stored after auto-calculation (or manual for roots like Gross)
        public decimal Amount { get; set; }

        // True when the amount was provided by the admin (e.g., Gross); false when auto-calculated
        public bool IsManual { get; set; }
    }
}
