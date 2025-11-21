using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.AttendanceDTO
{
    public class UpdateAttendanceDto
    {
        public int? Id { get; set; }         // Punch.Id (optional)
        public Guid? UserId { get; set; }    // User.Id (optional)

        public decimal? LopDays { get; set; }   // optional field
        public int? WfoCount { get; set; }      // optional field
    }
}