using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.DesignationDTO
{
    public class DesignationDto
    {
        public int Id { get; set; }
        public Guid? AdminId { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
    }
}

