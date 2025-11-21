using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{

    [Table("AssignWorkWeeks", Schema = "HRMS")]
    public class AssignWorkWeek
    {
        [Key] public int Id { get; set; }

        // WorkWeek rule being assigned
        [Required] public int WorkWeekRuleId { get; set; }

        // User being assigned the rule
        [Required] public Guid UserId { get; set; }

        // Admin who made the assignment
        public Guid? AdminId { get; set; }

        // When the assignment becomes effective
        [Required] public DateTime EffectiveFrom { get; set; }

        // When the assignment was created
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation property
        public WorkWeek? WorkWeekRule { get; set; }
    }
}