using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.notificationDTO
{
   public class HrmsAdminNotificationDto
    {
        public string Title { get; set; }
        public string Message { get; set; }
        public string ReceiverId { get; set; }
        public bool IsRead { get; set; }           // <-- new
        public DateTime CreatedAt { get; set; }    // optional, if you want
    }
    
}
