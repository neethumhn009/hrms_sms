using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface ICompanyRuleInterface
    {
        Task<IEnumerable<CompanyRules>> GetAllAsync(int schoolId);
        Task<CompanyRules?> GetByIdAsync(int id);
        Task AddAsync(CompanyRules entity);
        Task UpdateAsync(CompanyRules entity);
        Task DeleteAsync(int id, int schoolId);

        // NEW: Core engine that evaluates a user's leave attempt against rule settings
        Task<Result<LeaveValidationResultDto>> ValidateAndComputeLeaveAsync(LeaveValidationRequestDto request, CancellationToken ct = default);
    }
}
