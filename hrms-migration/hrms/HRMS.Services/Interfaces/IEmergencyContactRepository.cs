using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface IEmergencyContactRepository
    {
        // Basic CRUD operations with Result wrapper
        Task<Result<IEnumerable<UserEmergencyContact>>> GetAllAsync();
        Task<Result<IEnumerable<UserEmergencyContact>>> GetByUserAsync(Guid userId);
        Task<Result<UserEmergencyContact?>> GetByIdAsync(int id);
        Task<Result<bool>> DeleteAsync(int id);

        // Generic User Validation Methods
        Task<Result<bool>> ValidateUserExistsAsync(Guid userId);

        // Comprehensive CRUD Methods
        Task<Result<UserEmergencyContact>> CreateEmergencyContactAsync(EmergencyContactCreateDto dto);
        Task<Result<UserEmergencyContact>> UpdateEmergencyContactAsync(int id, EmergencyContactCreateDto dto);

        // Statistics and Utility Methods
        Task<Result<object>> GetUserStatsAsync(Guid userId);
        Result<object> GetValidationRules();
        Result<object> GetPhoneValidationRules();
        Task<Result<bool>> IsDuplicateContactAsync(Guid userId, string name, string phoneNumber, string relationship, int? excludeId = null);

        // Legacy methods (keep for backward compatibility)
        [Obsolete("Use CreateEmergencyContactAsync instead")]
        Task<(UserEmergencyContact? Contact, string? ErrorMessage)> AddAsync(EmergencyContactCreateDto dto);
        [Obsolete("Use UpdateEmergencyContactAsync instead")]
        Task<(UserEmergencyContact? Contact, string? ErrorMessage)> UpdateAsync(int id, EmergencyContactCreateDto dto);
    }
}