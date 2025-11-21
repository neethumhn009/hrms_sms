using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.DesignationDTO
{
    public class DesignationCreateDto
    {
        public Guid? AdminId { get; set; }

        [Required, MaxLength(50)]
        public string Name { get; set; } = default!;

        [MaxLength(500)]
        public string? Description { get; set; }
    }
}

