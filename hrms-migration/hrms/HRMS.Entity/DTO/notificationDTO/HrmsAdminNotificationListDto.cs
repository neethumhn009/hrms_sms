using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.notificationDTO
{
    public class HrmsAdminNotificationListDto
    {
        public int TotalCount { get; set; }
        public int UnreadCount { get; set; }
        public List<HrmsAdminNotificationDto> Items { get; set; }
            = new List<HrmsAdminNotificationDto>();
    }
}
