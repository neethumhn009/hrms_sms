using System;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.GeoFenceDTO
{
    public class UnassignBranchRequest
    {
        [Required] public Guid UserId { get; set; }
        [Required] public int BranchLocationId { get; set; }

        [Required] public int SchoolId { get; set; }
        [Required] public Guid AdminId { get; set; }
    }
}
