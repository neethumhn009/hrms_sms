
using HRMS.Entity.DTO.AssignRule;
using HRMS.Entity.DTO.AssignRuleDTO;
using HRMS.Entity.DTO.AttendanceRuleDTO;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Services.Interfaces
{
    public interface IAssignRuleRepository
    {
        Task<Result<List<GetAllUsersWithAssignedRulesResponse>>> GetAllUsersWithAssignedRulesAsync(int schoolId, CancellationToken cancellationToken);
        Task<Result<AssignRuleDto?>> GetAsync(int id, CancellationToken ct = default);

        Task<Result<List<int>>> CreateAsync(CreateAssignRuleDto dto, CancellationToken ct = default);
        Task<Result<List<int>>> CreateBulkAsync(CreateAssignRuleBulkDto dto, CancellationToken ct = default);

        Task<Result<bool>> UpdateAsync(int id, CreateAssignRuleDto dto, CancellationToken ct = default);
        Task<Result<bool>> DeleteAsync(int id, int schoolId, CancellationToken ct = default);
        Task<Result<AssignRuleDto>> GetUserRuleAssignmentsAsync(Guid userId, CancellationToken cancellationToken);
        Task<Result<List<UserAttendanceRuleListDto>>> GetAllUsersWithAttendanceRulesAsync(int schoolId, CancellationToken cancellationToken);
        Task<Result<UnassignRulesResultDto>> UnassignRulesAsync(Guid userId, UnassignRulesDto dto, CancellationToken ct = default);
        Task<Result<List<UserWithRulesDto>>> ListUsersForAdminAsync(Guid adminId, string? search, int page, int pageSize, CancellationToken ct = default);
    }
}
