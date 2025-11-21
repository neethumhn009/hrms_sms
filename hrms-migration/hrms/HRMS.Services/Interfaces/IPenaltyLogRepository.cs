using HRMS.Entity.DTO.PenaltyLogDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface IPenaltyLogRepository
    {
        Task<Result<IEnumerable<PenaltyLogResponseDto>>> GetBySchoolIdAsync(int schoolId);
        Task<IEnumerable<PenaltyLogResponseDto>> GetByUserWithDetailsAsync(Guid userId, int? schoolId = null);
        Task<PenaltyLog?> GetByIdAsync(int id);
        Task<IEnumerable<PenaltyLog>> GetByUserAsync(Guid id);
        Task<PenaltyLog> AddAsync(PenaltyLog penaltyLog);
        Task<PenaltyLog?> UpdateAsync(int id, PenaltyLog penaltyLog);
        Task<bool> DeleteAsync(int id);
    }
}
