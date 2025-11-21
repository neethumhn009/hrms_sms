using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.CompOffDTO
{
    public class CompOffUpdateDto
    {
        public int? PunchId { get; set; }

        [Range(typeof(decimal), "0", "9999999999")]
        public decimal? CreditedLeaves { get; set; }
    }
}

