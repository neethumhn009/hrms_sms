using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.DepartmentDTO
{
    public class DepartmentUpdateDto
    {
        public string Name { get; set; } = default!;
        public string? Description { get; set; }
    }
}
