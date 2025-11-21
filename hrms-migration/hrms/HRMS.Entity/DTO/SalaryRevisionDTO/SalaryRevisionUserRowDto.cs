using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.SalaryRevisionDTO
{
    public class SalaryRevisionUserRowDto
    {
        public Guid? UserId { get; set; }          // nullable to match SMS payload
        public string? EmpId { get; set; }         // exists in API response now (null until SMS adds it)
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public int? AssignmentId { get; set; }
        public decimal? GrossSalary { get; set; }
    }
}
