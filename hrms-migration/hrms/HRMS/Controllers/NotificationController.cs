using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using HRMS.Entity.DTO.notificationDTO;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace HRMS.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class NotificationController : ControllerBase
    {
        private readonly INotificationRepository _notificationRepository;
        private readonly ILogger<NotificationController> _logger;

        public NotificationController(
            INotificationRepository notificationRepository,
            ILogger<NotificationController> logger)
        {
            _notificationRepository = notificationRepository;
            _logger = logger;
        }

        // GET: api/Notification/hrms-admin
        [HttpGet("hrms-admin")]
        public async Task<ActionResult<Result<HrmsAdminNotificationListDto>>> GetForHrmsAdmin()
        {
            try
            {
                var hrmsAdminId = "HRMSAdmin"; // or from config/claims

                var notifications = await _notificationRepository.GetNotificationsForUserAsync(hrmsAdminId);
                var unreadCount = await _notificationRepository.GetUnreadCountAsync(hrmsAdminId);

                var dto = new HrmsAdminNotificationListDto
                {
                    TotalCount = notifications.Count,
                    UnreadCount = unreadCount,
                    Items = notifications.Select(n =>
                    {
                        // Decide title based on the message text
                        var title = n.Message != null &&
                                    n.Message.Contains("Resignation submitted", StringComparison.OrdinalIgnoreCase)
                            ? "Resignation From Staff"
                            : "Leave Apply From Staff";

                        return new HrmsAdminNotificationDto
                        {
                            Title = title,
                            Message = n.Message,
                            ReceiverId = n.UserId,
                            IsRead = n.IsRead,            // 0/1 flag for UI
                            CreatedAt = n.CreatedAt       // optional
                        };
                    }).ToList()
                };

                var result = new Result<HrmsAdminNotificationListDto>
                {
                    Success = true,
                    StatusCode = "200",
                    Data = dto
                };

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get HRMS admin notifications");

                var result = new Result<HrmsAdminNotificationListDto>
                {
                    Success = false,
                    StatusCode = "500",
                    Message = "Failed to load notifications",
                    Data = null
                };

                return StatusCode(500, result);
            }
        }

    }
}
