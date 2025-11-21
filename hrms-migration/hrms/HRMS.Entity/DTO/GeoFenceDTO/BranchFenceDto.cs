using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.GeoFenceDTO
{
    public class BranchFenceDto
    {
        public int SchoolId { get; set; }
        public int? BranchId { get; set; }
        public string? Name { get; set; }
        public double? Lat { get; set; }
        public double? Lon { get; set; }
        public double? Radius { get; set; }
    }

}
