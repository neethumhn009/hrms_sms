using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("FileManagers", Schema = "HRMS")]
    public class FileManager
    {
        [Key]
        public int Id { get; set; }
        public Guid? UserId { get; set; }
        public string? RequestType { get; set; }
        [MaxLength(50)]
        public string? Frmt { get; set; }
        public DateTime? ScheduleOn { get; set; }
        [MaxLength(50)]
        public string? Size { get; set; }
        [MaxLength(50)]
        public string? Status { get; set; }
        public string? SaveExcel { get; set; }
    }
}
