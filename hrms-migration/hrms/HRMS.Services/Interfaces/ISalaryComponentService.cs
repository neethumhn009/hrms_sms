using HRMS.Entity.DTO.SalaryComponentDTO;
using HRMS.Services.Common.Behaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface ISalaryComponentService
    {
        Task<Result<IEnumerable<SalaryComponentDto>>> GetAllAsync(int schoolId);
        Task<Result<IEnumerable<SalaryComponentDto>>> GetByAdminAsync(Guid adminId);
        Task<Result<SalaryComponentDto>> CreateAsync(SalaryComponentCreateDto dto);
        Task<Result<SalaryComponentDto?>> UpdateAsync(int id, SalaryComponentUpdateDto dto);
        Task<Result<bool>> DeleteAsync(int id, int schoolId);
    }
}
