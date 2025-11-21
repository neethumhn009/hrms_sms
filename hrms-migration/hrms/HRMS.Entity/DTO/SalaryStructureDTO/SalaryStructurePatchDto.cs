using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.SalaryStructureDTO
{
    public sealed class SalaryStructurePatchDto
    {
        public Guid AdminId { get; set; }
        public int SchoolId { get; set; }

        // optional header edits
        public string? Name { get; set; }
        public string? Description { get; set; }

        // optional partial list; only these are changed/added
        public List<SalaryStructureItemPatchDto>? Items { get; set; }
    }

    public sealed class SalaryStructureItemPatchDto
    {
        public int ComponentId { get; set; }
        public decimal Amount { get; set; }  // treat as manual override
    }

}
