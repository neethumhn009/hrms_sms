using HRMS.Entity.DTO.AssignSalaryStructureDTO;
using HRMS.Services.Common.Behaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface IAssignSalaryStructureService
    {
        Task<Result<AssignSalaryStructureDto>> CreateAsync(AssignSalaryStructureCreateDto dto);
        Task<Result<AssignSalaryStructureDto?>> GetByIdAsync(int id);
        Task<Result<AssignSalaryStructureDto?>> GetActiveByUserAsync(Guid userId);
        Task<Result<IEnumerable<AssignSalaryStructureDto>>> GetHistoryByUserAsync(Guid userId);
        Task<Result<IEnumerable<AssignSalaryStructureDto>>> GetByStructureAsync(int structureId);
        Task<Result<bool>> EndAsync(int id, DateTime effectiveTo);
        Task<Result<bool>> DeleteAsync(int id);
        Task<Result<IEnumerable<AssignSalaryStructureUserRowDto>>> GetUsersWithRulesBySchoolAsync(int schoolId);
        Task<Result<BulkAssignSalaryStructureResponseDto>> BulkAssignAsync(BulkAssignSalaryStructureCreateDto bulkDto, int schoolId);
    }
}

