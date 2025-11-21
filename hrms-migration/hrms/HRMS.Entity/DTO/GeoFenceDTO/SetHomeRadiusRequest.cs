using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.GeoFenceDTO
{
    public class SetHomeRadiusRequest
    {
        [Required] public int SchoolId { get; set;}
        [Required] public Guid AdminId { get; set; }
        [Required] public Guid UserId { get; set; }
        [Required, Range(1, 50000)] public double RadiusMeters { get; set; }
    }
}
