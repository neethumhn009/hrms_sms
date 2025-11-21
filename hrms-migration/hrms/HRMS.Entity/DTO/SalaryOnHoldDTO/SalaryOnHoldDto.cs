using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.SalaryOnHoldDTO
{
    public class SalaryOnHoldDto
    {
        public int Id { get; set; }
        public string? EmpId { get; set; } = string.Empty;
        public Guid UserId { get; set; }
        public Guid AdminId { get; set; }
        public int SchoolId { get; set; }
        public string PayAction { get; set; } = "Pay";
        public DateTime StartPeriod { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; } = "";
        public string? LastName { get; set; }
    }
}
