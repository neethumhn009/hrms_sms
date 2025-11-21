using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.CompanyPolicyDTO
{
    public class CompanyPolicyUpdateDto
    {
        [Required, MaxLength(100)]
        public string CompanyPolicies { get; set; } = default!;

        public string? PolicyDoc { get; set; }
    }
}