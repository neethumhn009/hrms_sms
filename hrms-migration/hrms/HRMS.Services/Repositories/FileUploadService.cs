using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HRMS.Services.Repositories
{
    public class FileUploadService : IFileUploadService
    {
        private readonly ILogger<FileUploadService> _logger;
        private readonly string _uploadDirectory;
        private readonly long _maxFileSize;
        private readonly string[] _allowedExtensions;

        public FileUploadService(ILogger<FileUploadService> logger, IConfiguration configuration)
        {
            _logger = logger;
            _uploadDirectory = configuration.GetValue<string>("FileUpload:ResignationLetters:Directory") ?? "uploads/resignation-letters";
            _maxFileSize = configuration.GetValue<long>("FileUpload:ResignationLetters:MaxFileSizeMB", 5) * 1024 * 1024; // Convert MB to bytes
            _allowedExtensions = configuration.GetSection("FileUpload:ResignationLetters:AllowedExtensions").Get<string[]>() ?? 
                                new[] { ".pdf", ".doc", ".docx" };

            // Ensure upload directory exists
            var fullPath = Path.Combine(Directory.GetCurrentDirectory(), _uploadDirectory);
            if (!Directory.Exists(fullPath))
            {
                Directory.CreateDirectory(fullPath);
                _logger.LogInformation("Created upload directory: {Directory}", fullPath);
            }
        }

        public async Task<(bool Success, string FilePath, string FileName, string FileExtension, long FileSize, string ErrorMessage)> UploadResignationLetterAsync(IFormFile file, Guid userId, int resignationId)
        {
            try
            {
                if (!IsValidResignationLetterFile(file))
                {
                    var maxSizeMB = _maxFileSize / (1024 * 1024);
                    var allowedExtensions = string.Join(", ", _allowedExtensions);
                    return (false, string.Empty, string.Empty, string.Empty, 0, 
                        $"Invalid file. Please upload a file with extensions ({allowedExtensions}) under {maxSizeMB}MB.");
                }

                // Generate unique filename with timestamp
                var fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();
                var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
                var uniqueFileName = $"resignation_{resignationId}_{userId}_{timestamp}{fileExtension}";
                var relativePath = Path.Combine(_uploadDirectory, uniqueFileName);
                var fullPath = Path.Combine(Directory.GetCurrentDirectory(), relativePath);

                // Ensure directory exists
                var directory = Path.GetDirectoryName(fullPath);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory!);
                }

                // Save the file
                using (var stream = new FileStream(fullPath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                _logger.LogInformation("Resignation letter uploaded successfully. File: {FileName}, User: {UserId}, Resignation: {ResignationId}, Size: {FileSize} bytes", 
                    uniqueFileName, userId, resignationId, file.Length);

                return (true, relativePath, file.FileName, fileExtension, file.Length, string.Empty);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading resignation letter for User: {UserId}, Resignation: {ResignationId}", userId, resignationId);
                return (false, string.Empty, string.Empty, string.Empty, 0, "An error occurred while uploading the file. Please try again.");
            }
        }

        public async Task<bool> DeleteFileAsync(string filePath)
        {
            try
            {
                if (string.IsNullOrEmpty(filePath))
                    return true;

                var fullPath = Path.Combine(Directory.GetCurrentDirectory(), filePath);
                if (File.Exists(fullPath))
                {
                    await Task.Run(() => File.Delete(fullPath));
                    _logger.LogInformation("File deleted successfully: {FilePath}", filePath);
                }
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting file: {FilePath}", filePath);
                return false;
            }
        }

        public async Task<(bool Success, byte[] FileBytes, string ContentType, string FileName)> DownloadFileAsync(string filePath)
        {
            try
            {
                if (string.IsNullOrEmpty(filePath))
                    return (false, Array.Empty<byte>(), string.Empty, string.Empty);

                var fullPath = Path.Combine(Directory.GetCurrentDirectory(), filePath);
                if (!File.Exists(fullPath))
                {
                    _logger.LogWarning("File not found for download: {FilePath}", filePath);
                    return (false, Array.Empty<byte>(), string.Empty, string.Empty);
                }

                var fileBytes = await File.ReadAllBytesAsync(fullPath);
                var fileName = Path.GetFileName(fullPath);
                var contentType = GetContentType(Path.GetExtension(fullPath));

                _logger.LogInformation("File downloaded successfully: {FilePath}, Size: {FileSize} bytes", filePath, fileBytes.Length);
                return (true, fileBytes, contentType, fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error downloading file: {FilePath}", filePath);
                return (false, Array.Empty<byte>(), string.Empty, string.Empty);
            }
        }

        public bool IsValidResignationLetterFile(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return false;
            }

            if (file.Length > _maxFileSize)
            {
                return false;
            }

            var fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();
            return _allowedExtensions.Contains(fileExtension);
        }

        public string GetContentType(string extension)
        {
            return extension.ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                _ => "application/octet-stream"
            };
        }
    }
}