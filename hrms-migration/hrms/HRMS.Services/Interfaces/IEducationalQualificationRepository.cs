using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface IEducationalQualificationRepository
    {
        // Basic CRUD operations with Result wrapper
        Task<Result<IEnumerable<EducationalQualificationDto>>> GetAllAsync(
                    CancellationToken cancellationToken = default);

        // Keep your per-user getter (also with verification)
        Task<Result<IEnumerable<EducationalQualificationDto>>> GetByUserIdAsync(
            Guid userId, CancellationToken cancellationToken = default); 
        //Task<Result<IEnumerable<EducationalQualification>>> GetByUserIdAsync(Guid userId);
        Task<Result<EducationalQualification?>> GetByIdAsync(int id);
        Task<Result<bool>> DeleteAsync(int id);

        // Comprehensive CRUD Methods with Result wrapper
        Task<Result<EducationalQualification>> CreateEducationalQualificationAsync(EducationalQualificationCreateDto dto);
        Task<Result<EducationalQualification>> UpdateEducationalQualificationAsync(int id, EducationalQualificationCreateDto dto);

        // Statistics and Utility Methods with Result wrapper
        Task<Result<object>> GetUserStatsAsync(Guid userId);
        Result<object> GetValidationRules();

        // User validation with Result wrapper
        Task<Result<bool>> ValidateUserExistsAsync(Guid userId);

        // Legacy methods (keep for backward compatibility)
        [Obsolete("Use CreateEducationalQualificationAsync instead")]
        Task<EducationalQualification> AddAsync(EducationalQualification entity);
        [Obsolete("Use UpdateEducationalQualificationAsync instead")]
        Task<EducationalQualification?> UpdateAsync(EducationalQualification entity);
    }
}