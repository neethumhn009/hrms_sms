using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.GeoFenceDTO
{
    public class AssignBranchRequest
    {
        public List<Guid> UserId { get; set; }
        [Required] public int BranchLocationId { get; set; }
        [Required] public int SchoolId { get; set; }
        [Required] public Guid AdminId { get; set; }
    }
}
