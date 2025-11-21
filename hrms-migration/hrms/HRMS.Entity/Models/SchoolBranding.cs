using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("SchoolBrandings", Schema = "HRMS")]
    public class SchoolBranding
    {
        [Key] public int Id { get; set; }
        [Required] public int SchoolId { get; set; }

        [Required, MaxLength(160)]
        public string DisplayName { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? LogoUrl { get; set; }

        [MaxLength(240)] public string? AddressLine1 { get; set; }
        [MaxLength(240)] public string? AddressLine2 { get; set; }
        [MaxLength(120)] public string? City { get; set; }
        [MaxLength(120)] public string? State { get; set; }
        [MaxLength(20)] public string? Pincode { get; set; }

        [MaxLength(120)] public string? Email { get; set; }
        [MaxLength(40)] public string? Phone { get; set; }

        [MaxLength(500)] public string? FooterNote { get; set; }

        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
