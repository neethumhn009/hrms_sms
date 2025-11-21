using HRMS.Entity.DTO.CompOffDTO;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Services.Interfaces
{
    public interface ICompOffService
    {
        Task<Result<IEnumerable<CompOffDto>>> GetAllAsync(int schoolId, CancellationToken cancellationToken);
        Task<Result<IEnumerable<CompOffDto>>> GetByUserAsync(Guid userId, CancellationToken cancellationToken = default);
        Task<Result<CompOffDto?>> GetByIdAsync(int id, CancellationToken cancellationToken = default);

        Task<Result<CompOffDto>> ApproveOrRejectAsync(int Id, CompOffApproveDto dto, CancellationToken cancellationToken = default);
        Task<Result<CompOffDto?>> UpdateAsync(int id, CompOffUpdateDto dto, CancellationToken cancellationToken = default);
        Task<Result<bool>> DeleteAsync(int id, CancellationToken cancellationToken = default);
    }
}

