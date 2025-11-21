using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.DepartmentDTO
{
    public class DepartmentDto
    {
        public int Id { get; set; }
        public int? AdminId { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
    }
}
