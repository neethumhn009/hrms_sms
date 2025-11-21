using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.Adhoc
{
    public class AdhocComponentDto
    {
        public int Id { get; set; }
        public int SchoolId { get; set; }
        public Guid AdminId { get; set; }
        public string ComponentName { get; set; }
    }

    public class AdhocComponentCreateDto
    {
        public int SchoolId { get; set; }
        public Guid AdminId { get; set; }

        [Required, MaxLength(50)]
        public string ComponentName { get; set; } = default!;
    }

    public class AdhocComponentUpdateDto
    {
        public int SchoolId { get; set; }
        public Guid AdminId { get; set; }

        [MaxLength(50)]
        public string ComponentName { get; set; }
    }
}
