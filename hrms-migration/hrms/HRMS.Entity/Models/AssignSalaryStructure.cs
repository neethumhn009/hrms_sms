using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace HRMS.Entity.Models
{
    [Table("AssignSalaryStructures", Schema = "HRMS")]
    public class AssignSalaryStructure
    {
        [Key] public int Id { get; set; }
        public string? employeeId { get; set; }
        [Required]
        public Guid UserId { get; set; }
        
        [Required] 
        public int SchoolId { get; set; }

        [Required]
        public int StructureId { get; set; }

        [ForeignKey(nameof(StructureId))]
        public virtual SalaryStructure Structure { get; set; } = default!;

        [Required] 
        public Guid AdminId { get; set; }

        [Required] 
        public DateTime EffectiveFrom { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
