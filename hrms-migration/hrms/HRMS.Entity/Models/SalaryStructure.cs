using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("SalaryStructures", Schema = "HRMS")]
    public class SalaryStructure
    {
        [Key] public int Id { get; set; }
        public Guid? UserId { get; set; }
        public Guid? AdminId { get; set; }
        public int SchoolId { get; set; }

        [MaxLength(100), Required]
        public string Name { get; set; } = default!;
        [MaxLength(500)]
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public virtual ICollection<SalaryStructureItem> Items { get; set; } = new List<SalaryStructureItem>();
    }
}
