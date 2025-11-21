using HRMS.Entity.DTO.UserVerifyDTO;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Services.Interfaces
{
    public interface IUserVerificationRepository
    {
        Task<Result<string>> VerifyUserDetailsAsync(int schoolId, List<VerifyFieldDto> verifications, Guid adminId, CancellationToken cancellationToken);

        Task<Result<IEnumerable<UserVerificationDetailsDto>>> GetUserVerificationDetailsAsync(int schoolId, CancellationToken cancellationToken);
        Task<Result<NotifyMissingInfoResult>> NotifyUsersWithMissingProfileDataAsync(NotifyMissingInfoRequest request, string adminId, CancellationToken cancellationToken);
    }
}