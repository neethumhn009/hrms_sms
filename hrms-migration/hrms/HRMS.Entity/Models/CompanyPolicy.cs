using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace HRMS.Entity.Models
{
    [Table("CompanyPolicies", Schema = "HRMS")]
    public class CompanyPolicy
    {
        [Key]
        public int Id { get; set; }
        public int? AdminId { get; set; }
        [MaxLength(100)]
        public string? CompanyPolicies { get; set; }
        public string? PolicyDoc { get; set; }
    }
}
