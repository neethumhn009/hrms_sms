using System;
using System.Threading.Tasks;
using HRMS.Services.Common.Behaviors;
using HRMS.Entity.DTO.PunchLogDTO;

namespace HRMS.Services.Interfaces
{
    public interface IPunchLogService
    {
        // USER
        Task<Result<DailyLogDto>> GetDailyAsync(Guid userId, DateTime date);
        Task<Result<MonthlyLogResponseDto>> GetMonthlyAsync(Guid userId, int year, int month, int? page = null, int? pageSize = null);

        // ADMIN (school-wide or single user)
        Task<Result<DailyLogsResponseDto>> GetDailyAllAsync(DateTime date);
        Task<Result<MonthlyLogResponseDto>> GetMonthlyAllAsync( int year, int month, int? page = null, int? pageSize = null, int? schoolId = null);

        // APPROVALS (requested anomalies)
        Task<Result<ApprovalResponseDto>> GetRequestedAsync(Guid? userId, int? schoolId, DateTime? startDate = null, DateTime? endDate = null, int? page = null, int? pageSize = null);

        Task<Result<ApprovalResponseDto>> GetRequestedAndApprovedAsync(Guid? userId, int? schoolId, DateTime? startDate = null, DateTime? endDate = null, int? page = null, int? pageSize = null);
        
        Task<(byte[] bytes, string contentType, string fileName)>
        ExportMonthlyAllAsync(int year, int month, int? schoolId, CancellationToken ct = default);

    }
}
