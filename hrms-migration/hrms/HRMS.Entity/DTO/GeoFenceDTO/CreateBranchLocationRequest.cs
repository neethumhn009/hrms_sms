using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System;

namespace HRMS.Entity.DTO.GeoFenceDTO
{
    public class CreateBranchLocationRequest
    {
        [Required, MaxLength(200)] public string Name { get; set; }
        [Required, Range(-90, 90)] public double Latitude { get; set; }
        [Required, Range(-180, 180)] public double Longitude { get; set; }
        [Required, Range(1, 50000)] public double RadiusMeters { get; set; }
        [Required] public int SchoolId { get; set; }
        [Required] public Guid AdminId { get; set; }
    }
}

