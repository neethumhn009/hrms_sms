using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface ICertificationRepository
    {
        // Basic CRUD operations with Result wrapper
        Task<Result<IEnumerable<Certification>>> GetAllAsync();
        Task<Result<IEnumerable<Certification>>> GetByUserAsync(Guid userId);
        Task<Result<Certification?>> GetByIdAsync(int id);
        Task<Result<bool>> DeleteAsync(int id);
        Task<Result<Certification?>> VerifyAsync(int id, Guid userId, Guid adminId, string? verifierName);

        // Generic User Validation Methods (keep existing tuple returns for validation)
        Task<(bool IsValid, string ErrorMessage)> ValidateUserExistsAsync(Guid userId);

        // Field Validation Methods (keep existing tuple returns for validation)
        (bool IsValid, string ErrorMessage) ValidateCertificationTitle(string title);
        (bool IsValid, string ErrorMessage) ValidateFile(IFormFile file);

        // Business Rules Validation Methods (keep existing tuple returns for validation)
        Task<(bool IsValid, string ErrorMessage)> ValidateBusinessRulesForCreateAsync(Guid userId, CourseType courseType, string title, long fileSize);
        Task<(bool IsValid, string ErrorMessage)> ValidateBusinessRulesForUpdateAsync(int id, Guid userId, CourseType courseType, string title, long? newFileSize = null);

        // Comprehensive Validation Methods (keep existing tuple returns for validation)
        Task<(bool IsValid, string ErrorMessage)> ValidateCreateRequestAsync(CertificationCreateDto dto);
        Task<(bool IsValid, string ErrorMessage)> ValidateUpdateRequestAsync(int id, CertificationUpdateDto dto, Guid userId);

        // Comprehensive CRUD Methods with Result wrapper
        Task<Result<Certification>> CreateCertificationAsync(CertificationCreateDto dto);
        Task<Result<Certification?>> UpdateCertificationAsync(int id, CertificationUpdateDto dto);
        Task<Result<object>> DeleteWithFileAsync(int id);

        // File Operations with Result wrapper
        Task<Result<(string physical, string? contentType)>> GetFileForViewAsync(int id);
        Task<Result<(byte[] content, string? contentType, string fileName)?>> GetFileForDownloadAsync(int id);

        // Statistics and Utility Methods with Result wrapper
        Task<Result<object>> GetUserStatsAsync(Guid userId);
        Task<Result<object>> CleanupOldCertificationsAsync(Guid userId);
        Result<object> GetValidationRules();

        // Admin Validation Method (keep existing tuple return for validation)
        Task<(bool IsValid, string ErrorMessage)> ValidateAdminUserAsync(Guid adminId);

        // Enhanced Verification Method with Result wrapper
        Task<Result<Certification?>> VerifyCertificationAsync(int id, Guid userId, Guid adminId, string? verifierName = null);

        // Utility methods (keep existing for internal use)
        (string physical, string? contentType) GetPhysicalPath(Certification certification);

        // Legacy methods (keep for backward compatibility)
        [Obsolete("Use CreateCertificationAsync instead")]
        Task<Certification> AddAsync(Certification cert);
        [Obsolete("Use UpdateCertificationAsync instead")]
        Task<Certification?> UpdateAsync(Certification cert);
    }
}