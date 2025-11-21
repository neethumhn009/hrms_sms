using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("EmployeeGeoFences", Schema = "HRMS")]
    public class EmployeeGeoFence
    {
        [Key] public int Id { get; set; }
        [Required] public Guid UserId { get; set; }
        public double? HomeLat { get; set; }
        public double? HomeLon { get; set; }
        public double? HomeRadius { get; set; }
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}

