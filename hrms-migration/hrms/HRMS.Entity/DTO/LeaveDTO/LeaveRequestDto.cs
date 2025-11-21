using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static HRMS.Entity.Models.StaffLeave;

namespace HRMS.Entity.DTO.LeaveDTO
{
    public class LeaveRequestDto
    {
        public int? LeaveType { get; set; } = default!;
        public DateTime? StartDate { get; set; }
        public SelectHalf? SelectHalf1 { get; set; }  
        public DateTime? EndDate { get; set; }
        public SelectHalf? SelectHalf2 { get; set; }  

        [Required, MinLength(2)]
        public string? Reason { get; set; }
    }
}
