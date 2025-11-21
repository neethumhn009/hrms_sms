//using HRMS.Entity.DTO.notificationDTO;
//using System;
//using System.Collections.Generic;
//using System.Linq;
//using System.Text;
//using System.Threading.Tasks;

//namespace HRMS.Services.Interfaces
//{
//    public interface ISmsApiClient
//    {
//        Task<List<NotificationControlDto>> GetNotificationControlBySchoolAsync(int schoolId);
//    }

//}
using HRMS.Entity.DTO.notificationDTO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface ISmsApiClient
    {
        Task<List<NotificationControlDto>> GetNotificationControlBySchoolAsync(int schoolId);
    }

}
