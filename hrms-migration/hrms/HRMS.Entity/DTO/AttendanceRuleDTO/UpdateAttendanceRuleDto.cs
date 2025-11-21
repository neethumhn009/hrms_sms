using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO

{
    public class UpdateAttendanceRuleDto : AttendanceRuleRequestDto
    {
        public int Id { get; set; }

        [Required]
        public int SchoolId { get; set; }

        [Required]
        public Guid AdminId { get; set; }

        [Required]
        [StringLength(200)]
        public string RuleName { get; set; }

        // Add other existing properties here
        // ...
    }
}
