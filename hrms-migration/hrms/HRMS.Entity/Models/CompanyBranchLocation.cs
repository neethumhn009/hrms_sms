using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("CompanyBranchLocations", Schema = "HRMS")]
    public class CompanyBranchLocation
    {
        [Key] public int Id { get; set; }

        [Required, MaxLength(200)]
        public string Name { get; set; } = string.Empty;
        public double? Lat { get; set; }
        public double? Lon { get; set; }
        public double? Radius { get; set; }
        public bool Active { get; set; } = true;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
