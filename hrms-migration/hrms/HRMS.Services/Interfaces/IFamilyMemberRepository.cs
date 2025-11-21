using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface IFamilyMemberRepository
    {
        // Basic CRUD operations with Result wrapper
        Task<Result<IEnumerable<FamilyMember>>> GetAllAsync();
        Task<Result<IEnumerable<FamilyMember>>> GetByUserAsync(Guid userId);
        Task<Result<FamilyMember?>> GetByIdAsync(int id);
        Task<Result<bool>> DeleteAsync(int id);

        // Generic User Validation Methods
        Task<Result<bool>> ValidateUserExistsAsync(Guid userId);

        // Field Validation Methods
        Result<bool> ValidateName(string name);
        Result<string> ValidateRelationship(string relationship);
        Result<bool> ValidateDateOfBirth(DateOnly? dateOfBirth, string relationship, bool isDependent);

        // Business Rules Validation Methods
        Task<Result<bool>> ValidateBusinessRulesForCreateAsync(Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent);
        Task<Result<bool>> ValidateBusinessRulesForUpdateAsync(int id, Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent);

        // Comprehensive Validation Methods
        Task<Result<bool>> ValidateCreateRequestAsync(Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent);
        Task<Result<bool>> ValidateUpdateRequestAsync(int id, Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent, Guid? originalUserId = null);

        // Comprehensive CRUD Methods
        Task<Result<FamilyMember>> CreateFamilyMemberAsync(Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent);
        Task<Result<FamilyMember>> UpdateFamilyMemberAsync(int id, Guid userId, string name, string relationship, DateOnly? dateOfBirth, bool isDependent);

        // Statistics and Utility Methods
        Task<Result<object>> GetUserStatsAsync(Guid userId);
        Result<object> GetValidationRules();

        // Legacy methods (keep for backward compatibility)
        [Obsolete("Use CreateFamilyMemberAsync instead")]
        Task<FamilyMember> AddAsync(FamilyMember member);
        [Obsolete("Use UpdateFamilyMemberAsync instead")]
        Task<FamilyMember?> UpdateAsync(FamilyMember member);
    }
}