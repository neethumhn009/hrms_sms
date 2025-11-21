using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.DesignationDTO
{
    public class DesignationUpdateDto
    {
        [Required, MaxLength(50)]
        public string Name { get; set; } = default!;

        [MaxLength(500)]
        public string? Description { get; set; }
    }
}

