using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.PunchLogDTO
{
    public sealed class DailyLogsResponseDto
    {
        public DateTime Date { get; set; }
        public List<DailyLogItemDto> Items { get; set; } = new();
    }

    public class UserDailyLogDto
    {
        public Guid UserId { get; set; }
        public DailyLogDto DailyLog { get; set; } = new();
    }

}
