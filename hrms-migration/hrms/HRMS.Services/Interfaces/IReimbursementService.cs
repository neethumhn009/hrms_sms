using HRMS.Entity.DTO.ReimbursementDTO;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Services.Interfaces
{
    public interface IReimbursementService
    {
        Task<Result<IEnumerable<ReimbursementDto>>> GetAllAsync(int schoolId);
        //Task<Result<ReimbursementDto?>> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
        Task<Result<IEnumerable<ReimbursementDto>>> GetAllByUserIdAsync(Guid userId, CancellationToken ct = default);

        Task<Result<ReimbursementDto>> CreateAsync(ReimbursementCreateDto dto, CancellationToken ct = default);
        Task<Result<ReimbursementDto>> ApproveAsync(int id, ReimbursementApproveRequest dto, CancellationToken ct = default);
        Task<Result<ReimbursementDto>> RejectAsync(int id, ReimbursementRejectRequest dto, CancellationToken ct = default);
        Task<Result<ReimbursementDto>> SetPendingAsync(int id, ReimbursementPendingRequest dto, CancellationToken ct = default);
        Task<Result<bool>> DeleteAsync(int id, int schoolId, CancellationToken ct = default);
    }

}
    