using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HRMS.Entity.Common.Enum;

namespace HRMS.Entity.Models
{
    [Table("CompanyProfiles", Schema = "HRMS")]

    public class CompanyProfile
    {
        [Key]
        public int Id { get; set; }
        public int? AdminId { get; set; }
        [MaxLength(40)]
        public string? RegisteredCompanyName { get; set; }
        [MaxLength(100)]
        public string? BrandName { get; set; }
        [MaxLength(100)]
        public string? Website { get; set; }
        [MaxLength(100)]
        public string? Domain { get; set; }
        [MaxLength(100)]
        public string? Fb { get; set; }
        [MaxLength(100)]
        public string? Twitter { get; set; }
        [MaxLength(100)]
        public string? Linkedin { get; set; }
        public string? Logo { get; set; }
        public string? InverseLogo { get; set; }
        [MaxLength(50)]
        public CompanyType TypeOfCompany { get; set; } = CompanyType.MainCompany;
    }
}
