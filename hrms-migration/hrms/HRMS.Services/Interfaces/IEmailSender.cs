using HRMS.Entity.Models;
using HRMS.Entity.DTO.UserDTO;

namespace HRMS.Services.Interfaces
{
    public interface IEmailSender
    {
        Task SendOtpAsync(string email, string otp);
        Task SendResignationSubmittedAsync(ResignationForm resignation, string userEmail, string userName);
        Task SendPendingResignationReminderAsync(ResignationForm resignation, UserResponse user);
        Task SendAutoApprovalNotificationAsync(ResignationForm resignation, string email, string userName);
    }
}
