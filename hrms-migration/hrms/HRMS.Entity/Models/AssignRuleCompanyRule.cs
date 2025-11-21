using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Domain.Entities
{
    [Table("AssignRuleCompanyRules", Schema = "HRMS")]
    public class AssignRuleCompanyRule
    {
        [Key]
        public int Id { get; set; }

        public int AssignRuleId { get; set; }
        public int CompanyRulesId { get; set; }
        public string LeaveBalance { get; set; } = "";
    }
}