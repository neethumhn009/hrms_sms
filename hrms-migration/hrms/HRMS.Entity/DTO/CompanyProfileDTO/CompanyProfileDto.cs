using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.CompanyProfileDTO
{
    public class CompanyProfileDto
    {
        public int Id { get; set; }
        public int? AdminId { get; set; }
        public string? RegisteredCompanyName { get; set; }
        public string? BrandName { get; set; }
        public string? Website { get; set; }
        public string? Domain { get; set; }
        public string? Fb { get; set; }
        public string? Twitter { get; set; }
        public string? Linkedin { get; set; }
        public string? Logo { get; set; }
        public string? InverseLogo { get; set; }
        public HRMS.Entity.Common.Enum.CompanyType TypeOfCompany { get; set; }
    }
}
