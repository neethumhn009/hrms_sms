using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.AssignSalaryStructureDTO
{
    public class AssignSalaryStructureUserRowDto
    {

        public Guid? UserId { get; set; }
        public string? EmployeeId { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; } = string.Empty; 
        public string? LastName { get; set; }
        public string? Department { get; set; }
        public string? Designation {  get; set; }
        public DateTime? EffectiveFrom { get; set; }
        public string? RulesApplied { get; set; } 
    }
}
