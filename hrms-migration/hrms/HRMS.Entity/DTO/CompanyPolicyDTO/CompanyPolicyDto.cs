using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace HRMS.Entity.DTO.CompanyPolicyDTO
{
    public class CompanyPolicyDto
    {
        public int Id { get; set; }
        public int? AdminId { get; set; }
        public string? CompanyPolicies { get; set; }
        public string? PolicyDoc { get; set; }
    }
}
