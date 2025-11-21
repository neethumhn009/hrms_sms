using System.ComponentModel.DataAnnotations;
using HRMS.Entity.Common.Enum;

namespace HRMS.Entity.DTO.CompOffDTO
{
    public class CompOffApproveDto
    {
        [Required]
        public Guid UserId { get; set; }

        [Required]
        public int PunchId { get; set; }

        [Required]
        public CompOffStatus? Status { get; set; }
    }

}
