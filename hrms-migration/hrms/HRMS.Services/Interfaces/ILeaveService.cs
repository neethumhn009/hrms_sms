using HRMS.Entity.DTO.LeaveDTO;
using HRMS.Entity.DTO.notificationDTO;
using HRMS.Services.Common.Behaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface ILeaveService
    {
        Task<IEnumerable<LeaveResponseDto>> GetAllAsync();
        Task<Result<IEnumerable<LeaveResponseDto>>> GetByUserAsync(Guid userId);
        Task<Result<LeaveResponseDto?>> GetByIdAsync(int id);

        Task<Result<LeaveResponseDto>> ApplyAsync(Guid userId, LeaveRequestDto dto);
        Task<bool> UpdateAsync(int id, Guid userId, LeaveRequestDto dto); 
        Task<bool> RequestCancelAsync(int id, Guid userId);
        Task<bool> DecideAsync(int id, Guid approverId, LeaveDecisionDto dto); 
        Task<IEnumerable<LeaveBalanceDto>> GetLeaveBalancesAsync(Guid userId);
        Task<LeaveSummaryDto> GetLeaveSummaryAsync(Guid userId);
        Task<LeaveBalanceTableDto> GetLeaveBalanceTableCustomAsync(Guid userId);
        
        // Manager specific methods for dual approval system
        Task<IEnumerable<LeaveResponseDto>> GetPendingLeavesForManagerAsync(Guid managerId);
        Task<Result<bool>> ManagerApproveLeaveAsync(int leaveId, Guid managerId, string? comment = null);
        Task<Result<bool>> ManagerRejectLeaveAsync(int leaveId, Guid managerId, string rejectionReason);
        Task<IEnumerable<LeaveResponseDto>> GetTeamLeavesAsync(Guid managerId);
        
        // Admin specific methods for dual approval system
        Task<Result<bool>> AdminApproveLeaveAsync(int leaveId, Guid adminId, string? comment = null);
        Task<Result<bool>> AdminRejectLeaveAsync(int leaveId, Guid adminId, string rejectionReason);
        Task<IEnumerable<LeaveResponseDto>> GetPendingLeavesForAdminAsync();
        Task<IEnumerable<LeaveResponseDto>> GetManagerApprovedLeavesAsync();
        // Backward compatibility methods
        Task<Result<bool>> ApproveLeaveAsync(int leaveId, Guid managerId, string?approvalComment = null);
        Task<Result<bool>> RejectLeaveAsync(int leaveId, Guid managerId,string rejectionReason);
        Task<Result<bool>> ManagerRevertLeaveAsync(int leaveId, Guid managerId, string? comment = null);
        Task<int> AutoApprovePendingLeavesForDateAsync(DateTime date);

        Task<byte[]> ExportAllLeavesToCsvAsync(int schoolId);



    }
}
