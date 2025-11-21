using HRMS.Entity.DTO.ResignationDTO;
using HRMS.Entity.DTO;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Http;

namespace HRMS.Services.Interfaces
{
    /// <summary>
    /// Service interface for managing resignation forms and related operations
    /// </summary>
    public interface IResignationService
    {
        // Existing methods
        Task<Result<IEnumerable<ResignationResponseDto>>> GetMineAsync(Guid userId);
        Task<Result<IEnumerable<ResignationResponseDto>>> GetForAdminAsync(int schoolId);
        Task<Result<IEnumerable<EmployeeWithCertificateDto>>> GetEmployeesWithGeneratedCertificatesAsync(int? schoolId = null);
        Task<Result<ResignationResponseDto?>> GetByIdAsync(int id);
        Task<Result<ResignationResponseDto>> CreateAsync(ResignationCreateDto dto, bool sendEmail = false);
        Task<Result<bool>> UpdateByEmployeeAsync(int id, Guid userId, ResignationUpdateDto dto);
        Task<Result<bool>> DeleteOwnAsync(int id, Guid userId);
        Task<Result<bool>> UpdateByAdminAsync(int id, Guid adminId, ResignationAdminUpdateDto dto);
        Task<Result<bool>> RejectAsync(int id, Guid adminId, string reason);
        Task<Result<bool>> CancelAsync(int id, Guid adminId);
        Task<Result<bool>> ToggleAllowEditAsync(int id);
        Task<Result<int>> AutoApproveDueTodayAsync();
        Task<Result<int>> SendPendingRemindersAsync(int daysPending = 7);
        Task<Result<int>> ProcessOverdueResignationsAsync();
        Task<Result<bool>> SendAutoApprovalNotificationAsync(int resignationId);
        
        // New file-related methods
        /// <summary>
        /// Uploads a resignation letter file for a specific resignation
        /// </summary>
        /// <param name="resignationId">The ID of the resignation</param>
        /// <param name="userId">The ID of the user uploading the file</param>
        /// <param name="file">The file to upload</param>
        /// <returns>Result containing the file path if successful</returns>  
        Task<Result<string>> UploadResignationLetterAsync(int resignationId, Guid userId, IFormFile file);
        
        /// <summary>
        /// Downloads a resignation letter file
        /// </summary>
        /// <param name="resignationId">The ID of the resignation</param>
        /// <returns>Result containing file bytes, content type, and filename</returns>
        Task<Result<(byte[] FileBytes, string ContentType, string FileName)>> DownloadResignationLetterAsync(int resignationId);
        
        /// <summary>
        /// Deletes a resignation letter file
        /// </summary>
        /// <param name="resignationId">The ID of the resignation</param>
        /// <param name="userId">The ID of the user requesting deletion</param>
        /// <returns>Result indicating success or failure</returns>
        Task<Result<bool>> DeleteResignationLetterAsync(int resignationId, Guid userId);
    }
}

