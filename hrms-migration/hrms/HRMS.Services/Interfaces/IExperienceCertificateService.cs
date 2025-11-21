using HRMS.Entity.DTO;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Services.Interfaces
{
    public interface IExperienceCertificateService
    {
        Task<Result<ExperienceCertificateDto>> GenerateAsync(int resignationId);
        Task<Result<byte[]>> DownloadAsync(int certificateId, Guid userId);
        Task<Result<IEnumerable<ExperienceCertificateDto>>> GetByUserAsync(Guid userId);
        Task<Result<ExperienceCertificateDto?>> GetByIdAsync(int id);
        Task<Result<bool>> DeleteAsync(int id);
        Task<Result<int>> AutoGenerateForEligibleResignationsAsync();
    }
}