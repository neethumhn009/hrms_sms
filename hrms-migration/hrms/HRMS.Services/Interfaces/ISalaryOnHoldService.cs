using HRMS.Entity.DTO.SalaryOnHoldDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Services.Interfaces
{
    public interface ISalaryOnHoldService
    {
        Task<Result<SalaryOnHoldDto>> CreateAsync(CreateSalaryOnHoldDto dto);
        Task<Result<SalaryOnHoldDto>> EditAsync(int id, SalaryOnHoldDto dto);
        Task<Result<IEnumerable<SalaryOnHoldDto>>> GetAllBySchoolAsync(int schoolId);
        Task<Result<SalaryOnHoldDto?>> GetByIdAsync(int id);
        Task<Result<SalaryOnHoldDto?>> GetByUserAsync(Guid userId);
        Task<Result<bool>> DeleteAsync(int id);
    }
}