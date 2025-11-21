// HRMS.Entity/Models/AssignRule.cs
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("AssignRules", Schema = "HRMS")]
    public class AssignRule
    {
        [Key] public int Id { get; set; }
        [Required] public int? SchoolId { get; set; }
        public Guid? AdminId { get; set; }
        [Required] public Guid? UserId { get; set; }

        [ForeignKey("CompanyRules")]
        public required int RuleId { get; set; }

        [MaxLength(30)]
        public string? EffectiveDate { get; set; }
        public decimal CreditedLeave { get; set; } = 0.0m;
        public virtual CompanyRules? RulesApplied { get; set; }
    }
}
