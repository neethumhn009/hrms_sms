using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HRMS.Services.Common.Behaviors;
using HRMS.Entity.DTO.Adhoc;

namespace HRMS.Services.Interfaces
{
    public interface IAdhocService
    {
        Task<Result<IEnumerable<AdhocDto>>> GetByUserAsync(Guid userId, int schoolId, int? year, int? month);
        Task<Result<AdhocDto>> CreateAsync(AdhocCreateDto dto);
        Task<Result<AdhocDto?>> UpdateAsync(int id, AdhocUpdateDto dto);
        Task<Result<IEnumerable<AdhocDto>>> GetBySchoolAsync(int schoolId, int? year = null, int? month = null, AdhocComponentType? type = null);
        Task<Result<bool>> DeleteAsync(int id, int schoolId);

    }
}


