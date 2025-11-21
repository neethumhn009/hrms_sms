using HRMS.Entity.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface INotificationRepository
    {
        Task AddNotificationAsync(Notification notification);

        // NEW: get notifications for a user (HRMS admin)
        Task<List<Notification>> GetNotificationsForUserAsync(string userId);

        // NEW: unread count for a user
        Task<int> GetUnreadCountAsync(string userId);
    }
}
