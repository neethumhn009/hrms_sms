using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HRMS.Entity.Models
{
    [Table("Runpayroll_lop", Schema ="HRMS")]
    public class RunpayrollLop
    {
        [Key]
        public int Id { get; set; }

        public Guid UserId { get; set; }
        public int LopDateYear { get; set; }
        public int LopDateMonth { get; set; }
        public decimal LopCount { get; set; }
    }
}
