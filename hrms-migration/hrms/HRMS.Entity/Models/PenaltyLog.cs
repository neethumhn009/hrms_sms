using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("PenaltyLog", Schema = "HRMS")]
    public class PenaltyLog
    {
        [Key]
        public int Id { get; set; }
        public Guid? UserId { get; set; }
        // Foreign Key to Punch
        public int? PunchId { get; set; }
        [ForeignKey("PunchId")]
        public virtual Punch? PunchData { get; set; }

        [MaxLength(50)]
        public string? AnomalyType { get; set; }

        [MaxLength(50)]
        public string? PenaltyType { get; set; }

        [MaxLength(50)]
        public string? LeaveType { get; set; }

        [MaxLength(50)]
        public string? Deduction { get; set; }

        [MaxLength(50)]
        public string? Month { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;


    }
}
