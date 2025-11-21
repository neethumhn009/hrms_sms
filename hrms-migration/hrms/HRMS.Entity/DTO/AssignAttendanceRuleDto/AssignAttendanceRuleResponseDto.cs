using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SMSystem.Entity.ModelDTO.AssignAttendanceRuleDto
{
    public class AssignAttendanceRuleResponseDto
    {
        public int Id { get; set; }

        public Guid? UserId { get; set; }

        public int? AttendanceRuleId { get; set; }
        public int DesignationId { get; set; }


        public DateTime? EffectiveDate { get; set; }
    }
}
