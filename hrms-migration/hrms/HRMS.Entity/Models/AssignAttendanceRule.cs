using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("AssignAttendanceRules", Schema = "HRMS")]
    public class AssignAttendanceRule
    {
        [Key]
        public int Id { get; set; }

        [ForeignKey("AttendanceRule")]
        public int? AttendanceRuleId { get; set; }

        public Guid? UserId { get; set; }

        public int DesignationId { get; set; }

        public DateTime? EffectiveDate { get; set; }

        // 🔥 NEW: Add these fields for proper tracking
        public Guid? AdminId { get; set; }

        [Required]
        public int SchoolId { get; set; }

        public virtual AttendanceRule AttendanceRule { get; set; }
    }
}
