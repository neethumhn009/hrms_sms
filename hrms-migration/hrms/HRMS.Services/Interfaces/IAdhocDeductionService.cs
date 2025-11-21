using HRMS.Entity.DTO.Adhoc;
using HRMS.Services.Common.Behaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface IAdhocDeductionService
    {
        Task<AdhocComponentDto?> GetByIdAsync(int id);
        Task<Result<IEnumerable<AdhocComponentDto>>> GetBySchoolAsync(int schoolId);
        Task<Result<AdhocComponentDto>> CreateAsync(AdhocComponentCreateDto dto);
        Task<Result<AdhocComponentDto?>> UpdateAsync(int id, AdhocComponentUpdateDto dto);
        Task<bool> DeleteAsync(int id, int schoolId);
        Task<Result<bool>> DeleteWithResultAsync(int id, int schoolId);
    }
}
