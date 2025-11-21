using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.CompanyPolicyDTO
{
    public class CompanyPolicyCreateDto
    {
        public int? AdminId { get; set; }

        [Required, MaxLength(100)]
        public string CompanyPolicies { get; set; } = default!; // title/name

        public string? PolicyDoc { get; set; } // URL/path
    }
}
