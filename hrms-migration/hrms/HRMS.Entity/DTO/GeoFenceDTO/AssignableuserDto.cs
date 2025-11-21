using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.GeoFenceDTO
{
    public sealed class AssignableUserDto
    {
        public Guid UserId { get; set; }
        public string? EmployeeId { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; } = "";
        public string? LastName { get; set; }
        public string? ProfileImageName { get; set; }
        public string? BranchName { get; set; }
        public double? HomeLat { get; set; }
        public double? HomeLon { get; set; }
        public double? HomeRadius { get; set; }
    }
}