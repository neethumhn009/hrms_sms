using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.AttendanceDTO
{
    public class AttendanceSummaryDto
    {
        public int Id { get; set; }
        public Guid? UserId { get; set; }
        public string employeeId { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }  
        public string? LastName { get; set; }
        public decimal? AppliedAbsentRate { get; set; }
        public decimal? AppliedAnomalyRate { get; set; }
        public List<string> AbsentDates { get; set; } = new();
        public int AbsentDays { get; set; }
        public int OutstandingAnomalies { get; set; }
        public decimal LopDays { get; set; }
        public decimal LossOfPayLeaveCount { get; set; }

        public int WfoCount { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
