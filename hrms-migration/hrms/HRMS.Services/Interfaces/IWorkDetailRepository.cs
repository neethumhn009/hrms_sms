using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Http;

namespace HRMS.Services.Interfaces
{
    public interface IWorkDetailRepository
    {
        // Basic CRUD operations with Result wrapper
        Task<Result<IEnumerable<WorkDetail>>> GetAllAsync();
        Task<Result<IEnumerable<WorkDetail>>> GetByUserAsync(Guid userId);
        Task<Result<WorkDetail?>> GetByIdAsync(int id);
        Task<Result<bool>> DeleteAsync(int id);
        Task<Result<WorkDetail?>> VerifyAsync(int id, Guid userId, Guid adminId, string? verifierName);
        
        // Statistical methods (these can remain as simple returns since they're used internally)
        Task<int> GetUserFileCountAsync(Guid userId);
        Task<long> GetUserTotalStorageBytesAsync(Guid userId);
        Task<int> GetUserCompanyFileCountAsync(Guid userId, string companyName);
        Task<IEnumerable<WorkDetail>> GetUserFilesByCompanyAsync(Guid userId, string companyName);
        
        // Generic User Validation Methods (keep existing tuple returns for validation)
        Task<(bool IsValid, string ErrorMessage)> ValidateUserExistsAsync(Guid userId);
        Task<(bool IsValid, string ErrorMessage)> ValidateAdminUserAsync(Guid adminId);
        Task<(bool IsValid, string ErrorMessage, List<Guid> InvalidUserIds)> ValidateUsersExistAsync(IEnumerable<Guid> userIds);
        
        // Enhanced business logic methods with user validation (keep existing for backward compatibility)
        Task<(bool IsValid, string ErrorMessage)> ValidateCreateRequestAsync(Guid userId, string companyName, IFormFile file, WorkDocumentType documentType, string description);
        Task<(bool IsValid, string ErrorMessage)> ValidateUpdateRequestAsync(int id, string companyName, IFormFile? newFile = null);
        Task<(object? Stats, string ErrorMessage)> GetUserStatsWithValidationAsync(Guid userId);
        Task<(WorkDetail? Result, string ErrorMessage)> VerifyWorkDetailAsync(int id, Guid userId, Guid adminId, string? verifierName = null);
        
        // Enhanced methods with Result wrapper
        Task<Result<WorkDetail>> CreateWorkDetailWithValidationAsync(Guid userId, string companyName, string description, WorkDocumentType documentType, IFormFile file);
        Task<Result<WorkDetail?>> UpdateWorkDetailAsync(int id, string companyName, string description, WorkDocumentType documentType, IFormFile? newFile = null);
        Task<Result<bool>> DeleteWithFileAsync(int id);
        Task<Result<object>> GetUserStatsAsync(Guid userId);
        Task<Result<int>> CleanupUserFilesAsync(Guid userId);
        
        // File operations with Result wrapper
        Task<Result<(string physical, string? contentType)>> GetFileForViewAsync(int id);
        Task<Result<(byte[] content, string? contentType, string fileName)?>> GetFileForDownloadAsync(int id);
        
        // Original methods (for backward compatibility)
        (bool IsValid, string ErrorMessage) ValidateUpdateRequest(string companyName, IFormFile? newFile = null);
        Task<WorkDetail> CreateWorkDetailAsync(Guid userId, string companyName, string description, WorkDocumentType documentType, IFormFile file);
        (string physical, string? contentType) GetPhysicalPath(WorkDetail workDetail);
        
        // Legacy methods (keep for backward compatibility)
        [Obsolete("Use CreateWorkDetailWithValidationAsync instead")]
        Task<WorkDetail> AddAsync(WorkDetail detail);
        [Obsolete("Use UpdateWorkDetailAsync instead")]
        Task<WorkDetail?> UpdateAsync(WorkDetail detail);
    }
}