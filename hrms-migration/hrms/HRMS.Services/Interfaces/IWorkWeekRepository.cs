using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface IWorkWeekRepository
    {
        // Core CRUD operations - All using Result wrapper
        Task<Result<WorkWeek>> CreateAsync(CreateWorkWeekDto dto, CancellationToken ct = default);
        Task<Result<WorkWeek>> UpdateAsync(int id, CreateWorkWeekDto dto, CancellationToken ct = default);
        Task<Result<bool>> DeleteAsync(int id, CancellationToken ct = default);

        // GET operations - Now using Result wrapper
        Task<Result<WorkWeek>> GetByIdAsync(int id, CancellationToken ct = default);
        Task<Result<IReadOnlyList<WorkWeek>>> ListAsync(CancellationToken ct = default);
        Task<Result<IEnumerable<WorkWeek>>> GetBySchoolIdAsync(int schoolId, CancellationToken ct = default);

        // Helper methods
        Task<bool> IsOffDayNameDuplicateAsync(string? offDayName, int schoolId, CancellationToken ct = default);
        Task<bool> IsDuplicateOffDayNameForUpdateAsync(string? offDayName, int schoolId, int excludeId, CancellationToken ct = default);
    }
}