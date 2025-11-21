using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("EmailConfigs", Schema = "HRMS")]
    public class EmailConfig
    {
        [Key]
        public int Id { get; set; }
        [MaxLength(50)]
        [EmailAddress]
        public string? Email { get; set; }
        [MaxLength(50)]
        public string? Password { get; set; }
        [MaxLength(50)]
        public string? Username { get; set; }
        [MaxLength(50)]
        public string? Designation { get; set; }
        [MaxLength(50)]
        public string? CName { get; set; }
        [MaxLength(50)]
        public string? Module { get; set; }
    }
}
