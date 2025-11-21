using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.SalaryRevisionDTO
{
    public class EditSalaryRevisionDto
    {
        [Required] public Guid AdminId { get; set; }

        [Required, Range(1, int.MaxValue, ErrorMessage = "schoolId must be > 0")]
        public int SchoolId { get; set; }
        [Required] public Dictionary<int, decimal> UpdatedComponents { get; set; } = new();
    }
}

