using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.notificationDTO
{
    public class NotificationControlDto
    {
        public bool notificationEnable { get; set; }
        public int notificationId { get; set; }
        public string notificationName { get; set; }
        public string notificationDescription { get; set; }
        public bool parentnotify { get; set; }
        public List<string> parentChannels { get; set; }
        public bool teachernotify { get; set; }
        public List<string> teacherChannels { get; set; }
        public bool drivernotify { get; set; }
        public List<string> driverChannels { get; set; }
        public bool superadminnotify { get; set; }
        public List<string> superadminchannels { get; set; }
        public bool adminnotify { get; set; }
        public List<string> adminchannels { get; set; }
        public bool hrmsadminnotify { get; set; }
        public List<string> hrmsadminchannels { get; set; }
        public bool libraryadminnotify { get; set; }
        public List<string> libraryadminchannels { get; set; }
        public int schoolId { get; set; }
    }
}

