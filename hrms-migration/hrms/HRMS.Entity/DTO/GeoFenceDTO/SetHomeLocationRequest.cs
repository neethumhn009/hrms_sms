using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.GeoFenceDTO
{
    public class SetHomeLocationRequest
    {
        [Required] public Guid UserId { get; set; }
        [Required, Range(-90, 90)] public double Latitude { get; set; }
        [Required, Range(-180, 180)] public double Longitude { get; set; }
        //[Range(1, 50000)] public double? RadiusMeters { get; set; }
    }

}
