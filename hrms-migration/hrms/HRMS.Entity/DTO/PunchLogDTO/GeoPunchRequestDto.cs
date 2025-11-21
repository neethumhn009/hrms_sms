using System;
using System.ComponentModel.DataAnnotations;
using HRMS.Entity.Models; // for WfhOrWfo enum (WorkFromHome/WorkFromOffice)

namespace HRMS.Entity.DTO.PunchDTO
{
    public class GeoPunchRequestDto
    {
        [Required] public Guid UserId { get; set; }

        public WfhOrWfo? WfhOrWfo { get; set; } 

        [Required, Range(-90, 90)] public double Latitude { get; set; }

        [Required, Range(-180, 180)] public double Longitude { get; set; }
    }
}
