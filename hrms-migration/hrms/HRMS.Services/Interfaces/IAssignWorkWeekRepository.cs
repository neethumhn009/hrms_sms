using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Services.Interfaces
{
    public interface IAssignWorkWeekRepository
    {
        // Bulk assignment operations with validations - Already using Result wrapper
        Task<Result<BulkAssignmentResultDto>> BulkAssignAsync(BulkAssignWorkWeekDto dto, CancellationToken ct = default);
        Task<Result<IReadOnlyList<AssignWorkWeek>>> AssignToUsersAsync(AssignWorkWeekToUsersDto dto, CancellationToken ct = default);
        
        // Query operations - Update to use Result wrapper
        Task<Result<IReadOnlyList<AssignWorkWeek>>> GetUserAssignmentsAsync(Guid userId, CancellationToken ct = default);
        Task<Result<IReadOnlyList<AssignWorkWeek>>> GetRuleAssignmentsAsync(int ruleId, CancellationToken ct = default);
        Task<Result<AssignWorkWeek?>> GetAssignmentAsync(Guid userId, int ruleId, CancellationToken ct = default);
        Task<Result<IReadOnlyList<AssignWorkWeek>>> GetAllAssignmentsAsync(CancellationToken ct = default);
        
        // Remove operations - Update to use Result wrapper
        Task<Result<bool>> RemoveUserAssignmentAsync(Guid userId, int ruleId, CancellationToken ct = default);
        Task<Result<bool>> RemoveAllUserAssignmentsAsync(Guid userId, CancellationToken ct = default);
        
        // Employee info for UI - Update to use Result wrapper
        Task<Result<IReadOnlyList<EmployeeInfoDto>>> GetEmployeesWithAssignmentsAsync(CancellationToken ct = default);
        
        // Update assignment operation with validations - Already using Result wrapper
        Task<Result<AssignWorkWeek>> UpdateAssignmentAsync(Guid userId, int currentRuleId, DateTime effectiveFrom, Guid? adminId, int? newWorkWeekRuleId = null, CancellationToken ct = default);
        Task<Result<BulkUpdateResultDto>> BulkUpdateAssignmentsAsync(BulkUpdateAssignWorkWeekDto dto, CancellationToken ct = default);

        // Assignment existence check - Update to use Result wrapper
        Task<Result<bool>> IsAssignmentExistsAsync(int workWeekRuleId, Guid userId, CancellationToken ct = default);
        Task<Result<IReadOnlyList<EmployeeInfoDto>>> GetAllUsersWithOptionalAssignmentsAsync(int schoolId, CancellationToken ct = default);
    }
}
