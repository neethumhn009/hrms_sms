using Microsoft.AspNetCore.Http;

namespace HRMS.Services.Interfaces
{
    /// <summary>
    /// Service interface for handling file upload operations
    /// </summary>
    public interface IFileUploadService
    {
        /// <summary>
        /// Uploads a resignation letter file
        /// </summary>
        /// <param name="file">The file to upload</param>
        /// <param name="userId">The user ID</param>
        /// <param name="resignationId">The resignation ID</param>
        /// <returns>Upload result with file information</returns>
        Task<(bool Success, string FilePath, string FileName, string FileExtension, long FileSize, string ErrorMessage)> UploadResignationLetterAsync(IFormFile file, Guid userId, int resignationId);
        
        /// <summary>
        /// Deletes a file from the file system
        /// </summary>
        /// <param name="filePath">The path of the file to delete</param>
        /// <returns>True if successful</returns>
        Task<bool> DeleteFileAsync(string filePath);
        
        /// <summary>
        /// Downloads a file as byte array
        /// </summary>
        /// <param name="filePath">The path of the file to download</param>
        /// <returns>File data including bytes, content type, and filename</returns>
        Task<(bool Success, byte[] FileBytes, string ContentType, string FileName)> DownloadFileAsync(string filePath);
        
        /// <summary>
        /// Validates if the uploaded file is a valid resignation letter file
        /// </summary>
        /// <param name="file">The file to validate</param>
        /// <returns>True if valid</returns>
        bool IsValidResignationLetterFile(IFormFile file);
        
        /// <summary>
        /// Gets the content type for a file extension
        /// </summary>
        /// <param name="extension">The file extension</param>
        /// <returns>The MIME content type</returns>
        string GetContentType(string extension);
    }
}