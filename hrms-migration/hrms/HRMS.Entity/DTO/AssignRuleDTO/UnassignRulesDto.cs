using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.AssignRuleDTO
{
    public sealed class UnassignRulesDto
    {
        public Guid AdminId { get; set; }
        public int SchoolId { get; set; }
        public List<int> RuleIds { get; set; } = new();
    }

    public sealed class UnassignRulesResultDto
    {
        public int DeletedCount { get; set; }
        public List<int> DeletedAssignRuleIds { get; set; } = new();
        public Guid UserId { get; set; }
    }
}
