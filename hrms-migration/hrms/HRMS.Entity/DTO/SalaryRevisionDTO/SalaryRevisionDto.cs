using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.SalaryRevisionDTO
{
    public class SalaryRevisionDto
    {
        public int AssignmentId { get; set; }
        public Guid UserId { get; set; }
        public string EmpId { get; set; }

        // NEW: split name fields
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }  // optional; return "" if none
        public string? LastName { get; set; }

        // (optional: keep for backward-compatibility; you can set it to null now)
        public string UserName { get; set; }

        public decimal GrossSalary { get; set; }
        public List<SalaryRevisionItemDto> Components { get; set; } = new();
        public DateTime? EffectiveFrom { get; set; }
        public string? SalaryStructureName { get; set; }
    }
}

