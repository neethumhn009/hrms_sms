using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Index(nameof(UserId), nameof(Year), nameof(Month), IsUnique = true)]
    public class PayrollAttendance
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public int AbsentDays { get; set; }
        public decimal LopDays { get; set; }
        public int WfoCount { get; set; }
        public int OutstandingAnomalies { get; set; }
        public string AbsentDates { get; set; } = string.Empty; // store as CSV or JSON
        public decimal LossOfPayLeaveCount { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
    }
}
