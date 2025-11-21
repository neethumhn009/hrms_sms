using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
   
    public class AdhocDeduction
    {
        [Key] public int Id { get; set; }
        public Guid AdminId { get; set; }
        public int SchoolId { get; set; }
        [MaxLength(50)]
        public string ComponentName { get; set; }
    }
}