using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HRMS.Entity.Common.Enum;

namespace HRMS.Entity.Models
{
    [Table("CompOffs", Schema = "HRMS")]
    public class CompOff
    {
        [Key]
        public int Id { get; set; }
        public Guid? UserId { get; set; }
        public int? PunchId { get; set; }
        [ForeignKey(nameof(PunchId))]
        public virtual Punch? Punch { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal? CreditedLeaves { get; set; }
        public CompOffStatus? Status { get; set; }
        public Guid? AdminId { get; set; }
        
        [ForeignKey("AssignRule")]
        public int? AssignRuleId { get; set; }
        // store only date; default set in OnModelCreating
        public DateTime CreatedAt { get; set; }
        public AssignRule AssignRule { get; set; }

    }
}

