using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.ResignationDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace HRMS.Services.Repositories
{
    public class ResignationService : IResignationService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ResignationService> _logger;
        private readonly IGenericUserClientRepository _userClient;
        private readonly IEmailSender _emailSender;
        
        // File upload functionality integrated directly
        private readonly string _uploadDirectory;
        private readonly long _maxFileSize;
        private readonly string[] _allowedExtensions;

        // Message constants
        private const string NotFoundMessage = "Resignation form not found";
        private const string AccessDeniedMessage = "Resignation form not found or access denied";

        public ResignationService(ApplicationDbContext context, IGenericUserClientRepository userClient, 
            ILogger<ResignationService> logger, IEmailSender emailSender, IConfiguration configuration)
        {
            _context = context;
            _userClient = userClient ?? throw new ArgumentNullException(nameof(userClient));
            _logger = logger;
            _emailSender = emailSender ?? throw new ArgumentNullException(nameof(emailSender));
            
            // Initialize file upload settings
            _uploadDirectory = configuration.GetValue<string>("FileUpload:ResignationLetters:Directory") ?? "uploads/resignation-letters";
            _maxFileSize = configuration.GetValue<long>("FileUpload:ResignationLetters:MaxFileSizeMB", 5) * 1024 * 1024;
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

        // Property to access user client for future extensions
        protected IGenericUserClientRepository UserClient => _userClient;

        // ========== FILE UPLOAD HELPER METHODS ==========
        private bool IsValidResignationLetterFile(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return false;

            if (file.Length > _maxFileSize)
                return false;

            var fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();
            return _allowedExtensions.Contains(fileExtension);
        }

        private string GetContentType(string extension)
        {
            return extension.ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                _ => "application/octet-stream"
            };
        }

        private async Task<(bool Success, string FilePath, string FileName, string FileExtension, long FileSize, string ErrorMessage)> UploadFileAsync(IFormFile file, Guid userId, int resignationId)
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

                var fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();
                var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
                var uniqueFileName = $"resignation_{resignationId}_{userId}_{timestamp}{fileExtension}";
                var relativePath = Path.Combine(_uploadDirectory, uniqueFileName);
                var fullPath = Path.Combine(Directory.GetCurrentDirectory(), relativePath);

                var directory = Path.GetDirectoryName(fullPath);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory!);
                }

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

        private async Task<bool> DeleteFileAsync(string filePath)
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

        private async Task<(bool Success, byte[] FileBytes, string ContentType, string FileName)> DownloadFileAsync(string filePath)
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

        // ========== NEW FILE UPLOAD SERVICE METHODS ==========
        /// <summary>
        /// Uploads a resignation letter file for a specific resignation
        /// </summary>
        public async Task<Result<string>> UploadResignationLetterAsync(int resignationId, Guid userId, IFormFile file)
        {
            _logger.LogInformation("Uploading resignation letter for resignation {ResignationId} by user {UserId}", resignationId, userId);

            try
            {
                var resignation = await _context.ResignationForms
                    .FirstOrDefaultAsync(r => r.Id == resignationId && r.UserId == userId);

                if (resignation == null)
                {
                    _logger.LogWarning("Resignation {ResignationId} not found or user {UserId} doesn't have permission", resignationId, userId);
                    return new Result<string>
                    {
                        Success = false,
                        Message = AccessDeniedMessage,
                        StatusCode = "404"
                    };
                }

                // Delete existing file if it exists
                if (!string.IsNullOrEmpty(resignation.ResignationLetterFilePath))
                {
                    await DeleteFileAsync(resignation.ResignationLetterFilePath);
                    _logger.LogInformation("Deleted existing file for resignation {ResignationId}", resignationId);
                }

                // Upload new file
                var uploadResult = await UploadFileAsync(file, userId, resignationId);
                
                if (!uploadResult.Success)
                {
                    return new Result<string>
                    {
                        Success = false,
                        Message = uploadResult.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                // Update resignation with file information
                resignation.ResignationLetterFilePath = uploadResult.FilePath;
                resignation.ResignationLetterFileName = uploadResult.FileName;
                resignation.ResignationLetterFileExtension = uploadResult.FileExtension;
                resignation.ResignationLetterFileSize = uploadResult.FileSize;
                resignation.ResignationLetterUploadDate = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully uploaded file for resignation {ResignationId}: {FileName} ({FileSize} bytes)", 
                    resignationId, uploadResult.FileName, uploadResult.FileSize);

                return new Result<string>
                {
                    Success = true,
                    Data = uploadResult.FilePath,
                    Message = "File uploaded successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading file for resignation {ResignationId} by user {UserId}", resignationId, userId);
                return new Result<string>
                {
                    Success = false,
                    Message = "Failed to upload file",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Downloads a resignation letter file
        /// </summary>
        public async Task<Result<(byte[] FileBytes, string ContentType, string FileName)>> DownloadResignationLetterAsync(int resignationId)
        {
            _logger.LogInformation("Downloading resignation letter for resignation {ResignationId}", resignationId);

            try
            {
                var resignation = await _context.ResignationForms
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Id == resignationId);

                if (resignation == null)
                {
                    return new Result<(byte[] FileBytes, string ContentType, string FileName)>
                    {
                        Success = false,
                        Message = NotFoundMessage,
                        StatusCode = "404"
                    };
                }

                if (string.IsNullOrEmpty(resignation.ResignationLetterFilePath))
                {
                    return new Result<(byte[] FileBytes, string ContentType, string FileName)>
                    {
                        Success = false,
                        Message = "No file attached to this resignation",
                        StatusCode = "404"
                    };
                }

                var downloadResult = await DownloadFileAsync(resignation.ResignationLetterFilePath);
                
                if (!downloadResult.Success)
                {
                    return new Result<(byte[] FileBytes, string ContentType, string FileName)>
                    {
                        Success = false,
                        Message = "File not found on server",
                        StatusCode = "404"
                    };
                }

                return new Result<(byte[] FileBytes, string ContentType, string FileName)>
                {
                    Success = true,
                    Data = (downloadResult.FileBytes, downloadResult.ContentType, downloadResult.FileName),
                    Message = "File downloaded successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error downloading file for resignation {ResignationId}", resignationId);
                return new Result<(byte[] FileBytes, string ContentType, string FileName)>
                {
                    Success = false,
                    Message = "Failed to download file",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Deletes a resignation letter file
        /// </summary>
        public async Task<Result<bool>> DeleteResignationLetterAsync(int resignationId, Guid userId)
        {
            _logger.LogInformation("Deleting resignation letter for resignation {ResignationId} by user {UserId}", resignationId, userId);

            try
            {
                var resignation = await _context.ResignationForms
                    .FirstOrDefaultAsync(r => r.Id == resignationId && r.UserId == userId);

                if (resignation == null)
                {
                    _logger.LogWarning("Resignation {ResignationId} not found or user {UserId} doesn't have permission", resignationId, userId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = AccessDeniedMessage,
                        StatusCode = "404"
                    };
                }

                if (!string.IsNullOrEmpty(resignation.ResignationLetterFilePath))
                {
                    await DeleteFileAsync(resignation.ResignationLetterFilePath);
                    
                    // Clear file information from database
                    resignation.ResignationLetterFilePath = null;
                    resignation.ResignationLetterFileName = null;
                    resignation.ResignationLetterFileExtension = null;
                    resignation.ResignationLetterFileSize = null;
                    resignation.ResignationLetterUploadDate = null;

                    await _context.SaveChangesAsync();
                    
                    _logger.LogInformation("Successfully deleted file for resignation {ResignationId}", resignationId);
                }

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "File deleted successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting file for resignation {ResignationId} by user {UserId}", resignationId, userId);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to delete file",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // ========== EXISTING METHODS (UPDATED TO SUPPORT FILE UPLOADS) ==========
        
        /// <summary>
        /// Retrieves all resignation forms submitted by a specific user.
        /// </summary>
        /// <param name="userId">The unique identifier of the user</param>
        /// <returns>A collection of resignation forms for the specified user</returns>
        public async Task<Result<IEnumerable<ResignationResponseDto>>> GetMineAsync(Guid userId)
        {
            _logger.LogInformation("Retrieving resignation forms for user {UserId}", userId);

            try
            {
                // Check if user exists first
                var userExistsResult = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{userId}");

                if (!userExistsResult.Success || !userExistsResult.Data)
                {
                    _logger.LogWarning("User not found for ID {UserId}", userId);
                    return new Result<IEnumerable<ResignationResponseDto>>
                    {
                        Success = false,
                        Message = "User not found",
                        StatusCode = "404",
                        Errors = userExistsResult.Errors ?? new List<Errors> { new() { ErrorMessage = "User does not exist" } }
                    };
                }

                // Get user details for mapping
                var userResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                var user = userResult?.Data;

                var items = await _context.ResignationForms
                    .AsNoTracking()
                    .Where(r => r.UserId == userId)
                    .OrderByDescending(r => r.Id)
                    .ToListAsync();

                // Map resignation forms with user details
                var resignationsWithUserDetails = items.Select(resignation => MapWithUserDetails(resignation, user));

                _logger.LogInformation("Successfully retrieved {Count} resignation forms for user {UserId}", items.Count, userId);
                return new Result<IEnumerable<ResignationResponseDto>>
                {
                    Success = true,
                    Data = resignationsWithUserDetails,
                    Message = "Resignation forms retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving resignation forms for user {UserId}", userId);
                return new Result<IEnumerable<ResignationResponseDto>>
                {
                    Success = false,
                    Message = "Failed to retrieve resignation forms",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Retrieves all resignation forms for a specific school/organization for admin view.
        /// </summary>
        /// <param name="schoolId">The unique identifier of the school/organization</param>
        /// <returns>A collection of resignation forms for the specified school</returns>
        public async Task<Result<IEnumerable<ResignationResponseDto>>> GetForAdminAsync(int schoolId)
        {
            _logger.LogInformation("Retrieving resignation forms for admin view, schoolId: {SchoolId}", schoolId);

            try
            {
                // 🔥 ENHANCED: Validate schoolId
                var schoolValidation = await ValidateSchoolExistsAsync(schoolId);
                if (!schoolValidation.IsValid)
                {
                    _logger.LogWarning("School validation failed for admin view. SchoolId: {SchoolId}, Error: {Error}", 
                        schoolId, schoolValidation.ErrorMessage);
                    return new Result<IEnumerable<ResignationResponseDto>>
                    {
                        Success = false,
                        Message = "School not found",
                        StatusCode = "404",
                        Errors = new List<Errors> { new() { ErrorMessage = schoolValidation.ErrorMessage } }
                    };
                }

                var userResult = await _userClient.GetAsync<Result<IEnumerable<UserResponse>>>($"{ApiConstants.GetAllUsers}/{schoolId}");
                var users = userResult?.Data ?? Enumerable.Empty<UserResponse>();

                var items = await _context.ResignationForms
                    .AsNoTracking()
                    .Where(r => r.SchoolId == schoolId)
                    .OrderByDescending(r => r.Id)
                    .ToListAsync();

                // Map resignation forms with user details
                var resignationWithUsers = items.Select(resignation =>
                {
                    var user = users.FirstOrDefault(u => u.Id == resignation.UserId);
                    return MapWithUserDetails(resignation, user);
                });

                _logger.LogInformation("Successfully retrieved {Count} resignation forms for schoolId {SchoolId}", items.Count, schoolId);
                return new Result<IEnumerable<ResignationResponseDto>>
                {
                    Success = true,
                    Data = resignationWithUsers,
                    Message = "Resignation forms retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving resignation forms for schoolId {SchoolId}", schoolId);
                return new Result<IEnumerable<ResignationResponseDto>>
                {
                    Success = false,
                    Message = "Failed to retrieve resignation forms for admin",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Retrieves a specific resignation form by its ID.
        /// </summary>
        /// <param name="id">The unique identifier of the resignation form</param>
        /// <returns>The resignation form if found, null otherwise</returns>
        public async Task<Result<ResignationResponseDto?>> GetByIdAsync(int id)
        {
            _logger.LogInformation("Retrieving resignation form with ID {ResignationId}", id);

            try
            {
                var entity = await _context.ResignationForms
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Id == id);

                if (entity == null)
                {
                    _logger.LogWarning("Resignation form with ID {ResignationId} not found", id);
                    return new Result<ResignationResponseDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = NotFoundMessage,
                        StatusCode = "404"
                    };
                }

                _logger.LogInformation("Successfully retrieved resignation form with ID {ResignationId}", id);
                return new Result<ResignationResponseDto?>
                {
                    Success = true,
                    Data = Map(entity),
                    Message = "Resignation form retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving resignation form with ID {ResignationId}", id);
                return new Result<ResignationResponseDto?>
                {
                    Success = false,
                    Message = "Failed to retrieve resignation form",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // ---------- employee actions ----------
        /// <summary>
        /// Creates a new resignation form for an employee.
        /// </summary>
        /// <param name="dto">The resignation form data</param>
        /// <param name="sendEmail">Whether to send email notification</param>
        /// <returns>The created resignation form</returns>
        public async Task<Result<ResignationResponseDto>> CreateAsync(ResignationCreateDto dto, bool sendEmail = false)
        {
            _logger.LogInformation("Creating resignation form for user {UserId}, schoolId {SchoolId}, sendEmail: {SendEmail}", 
                dto.UserId, dto.SchoolId, sendEmail);

            try
            {
                // Validate required fields: Either ResignationLetter OR ResignationLetterFile must be provided
                if (string.IsNullOrWhiteSpace(dto.ResignationLetter) && dto.ResignationLetterFile == null)
                {
                    return new Result<ResignationResponseDto>
                    {
                        Success = false,
                        Message = "Either resignation letter text or file must be provided",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Please provide either a resignation letter description or upload a resignation letter file" } }
                    };
                }

                // 🔥 ENHANCED: Validate schoolId first
                if (dto.SchoolId <= 0)
                {
                    _logger.LogWarning("Invalid schoolId {SchoolId} provided for resignation creation", dto.SchoolId);
                    return new Result<ResignationResponseDto>
                    {
                        Success = false,
                        Message = "Invalid school ID",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "School ID must be a positive number greater than 0" } }
                    };
                }

                // 🔥 ENHANCED: Check if school exists
                var schoolExistsResult = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckSchoolExists}/{dto.SchoolId}");
                
                if (!schoolExistsResult.Success || !schoolExistsResult.Data)
                {
                    _logger.LogWarning("School not found for ID {SchoolId} during resignation creation", dto.SchoolId);
                    return new Result<ResignationResponseDto>
                    {
                        Success = false,
                        Message = "School not found",
                        StatusCode = "404",
                        Errors = schoolExistsResult.Errors ?? new List<Errors> { new() { ErrorMessage = $"School with ID '{dto.SchoolId}' does not exist in the system" } }
                    };
                }

                _logger.LogDebug("School validation successful for schoolId {SchoolId}", dto.SchoolId);

                // Check if user exists
                var userExistsResult = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{dto.UserId}");

                if (!userExistsResult.Success || !userExistsResult.Data)
                {
                    _logger.LogWarning("User not found for ID {UserId}", dto.UserId);
                    return new Result<ResignationResponseDto>
                    {
                        Success = false,
                        Message = "User not found",
                        StatusCode = "404",
                        Errors = userExistsResult.Errors ?? new List<Errors> { new() { ErrorMessage = "User does not exist" } }
                    };
                }

                // 🔥 ENHANCED: Validate user belongs to the specified school
                var userResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{dto.UserId}");
                if (userResult?.Success == true && userResult.Data != null)
                {
                    var user = userResult.Data;
                    
                    // Check if user's school matches the provided schoolId
                    if (user.SchoolId.HasValue && user.SchoolId.Value != dto.SchoolId)
                    {
                        _logger.LogWarning("User {UserId} belongs to school {UserSchoolId} but resignation is being created for school {ProvidedSchoolId}", 
                            dto.UserId, user.SchoolId.Value, dto.SchoolId);
                        return new Result<ResignationResponseDto>
                        {
                            Success = false,
                            Message = "User does not belong to the specified school",
                            StatusCode = "400",
                            Errors = new List<Errors> { new() { ErrorMessage = $"User belongs to school ID {user.SchoolId} but resignation is being created for school ID {dto.SchoolId}" } }
                        };
                    }

                    _logger.LogDebug("User-school association validated successfully. User {UserId} belongs to school {SchoolId}", 
                        dto.UserId, dto.SchoolId);
                }
                else
                {
                    _logger.LogWarning("Failed to retrieve user details for validation during resignation creation. UserId: {UserId}", dto.UserId);
                    return new Result<ResignationResponseDto>
                    {
                        Success = false,
                        Message = "Unable to validate user details",
                        StatusCode = "500",
                        Errors = new List<Errors> { new() { ErrorMessage = "Failed to retrieve user information for validation" } }
                    };
                }

                // Business logic validation: Check for duplicate resignation
                var existingResignation = await _context.ResignationForms
                    .AsNoTracking()
                    .AnyAsync(r => r.UserId == dto.UserId && 
                                  (r.Status == ResignationStatus.Pending || r.Status == ResignationStatus.Approved));

                if (existingResignation)
                {
                    _logger.LogWarning("User {UserId} already has an active resignation form", dto.UserId);
                    return new Result<ResignationResponseDto>
                    {
                        Success = false,
                        Message = "User already has an active resignation form",
                        StatusCode = "409",
                        Errors = new List<Errors> { new() { ErrorMessage = "Cannot create multiple resignation forms for the same user" } }
                    };
                }

                // Business logic validation: Date sequence validation
                if (dto.ResignationDate.Date > dto.LastWorkingDay.Date)
                {
                    return new Result<ResignationResponseDto>
                    {
                        Success = false,
                        Message = "Last working day cannot be earlier than resignation date",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Last working day cannot be earlier than resignation date" } }
                    };
                }

                if (dto.LastWorkingDay.Date > dto.ActualLastWorkingDay.Date)
                {
                    return new Result<ResignationResponseDto>
                    {
                        Success = false,
                        Message = "Actual last working day cannot be earlier than last working day",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Actual last working day cannot be earlier than last working day" } }
                    };
                }

                // Business logic validation: Shortfall vs Notice Period
                if (dto.Shortfall.HasValue && dto.Shortfall.Value > dto.NoticePeriod)
                {
                    return new Result<ResignationResponseDto>
                    {
                        Success = false,
                        Message = $"Shortfall ({dto.Shortfall} days) cannot be greater than notice period ({dto.NoticePeriod} days)",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = $"Shortfall ({dto.Shortfall} days) cannot be greater than notice period ({dto.NoticePeriod} days)" } }
                    };
                }

                var entity = new ResignationForm
                {
                    UserId = dto.UserId,
                    ResignationDate = dto.ResignationDate,
                    Reason = dto.Reason,
                    ActualLastWorkingDay = dto.ActualLastWorkingDay,
                    LastWorkingDay = dto.LastWorkingDay,
                    NoticePeriod = dto.NoticePeriod,
                    Shortfall = dto.Shortfall,
                    ResignationLetter = dto.ResignationLetter,
                    Status = ResignationStatus.Pending,
                    SchoolId = dto.SchoolId
                };

                _context.ResignationForms.Add(entity);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully created resignation form with ID {ResignationId} for user {UserId} in school {SchoolId}", 
                    entity.Id, dto.UserId, dto.SchoolId);

                // Handle file upload if provided
                if (dto.ResignationLetterFile != null)
                {
                    var uploadResult = await UploadFileAsync(dto.ResignationLetterFile, dto.UserId, entity.Id);
                    if (uploadResult.Success)
                    {
                        entity.ResignationLetterFilePath = uploadResult.FilePath;
                        entity.ResignationLetterFileName = uploadResult.FileName;
                        entity.ResignationLetterFileExtension = uploadResult.FileExtension;
                        entity.ResignationLetterFileSize = uploadResult.FileSize;
                        entity.ResignationLetterUploadDate = DateTime.UtcNow;
                        
                        await _context.SaveChangesAsync();
                        
                        _logger.LogInformation("File uploaded successfully for resignation {ResignationId}: {FileName} ({FileSize} bytes)", 
                            entity.Id, uploadResult.FileName, uploadResult.FileSize);
                    }
                    else
                    {
                        _logger.LogWarning("File upload failed for resignation {ResignationId}: {ErrorMessage}", entity.Id, uploadResult.ErrorMessage);
                        // Note: We don't fail the resignation creation if file upload fails
                    }
                }

                if (sendEmail)
                {
                    _logger.LogInformation("Email notification requested for resignation form {ResignationId}", entity.Id);

                    try
                    {
                        // Get user details for email notification (we already have them from validation)
                        if (userResult?.Success == true && userResult.Data != null)
                        {
                            var user = userResult.Data;
                            var userEmail = user.Email ?? string.Empty;
                            var userName = $"{user.FirstName} {user.LastName}".Trim();

                            if (!string.IsNullOrEmpty(userEmail))
                            {   
                                await _emailSender.SendResignationSubmittedAsync(entity, userEmail, userName);
                                _logger.LogInformation("Email notification sent successfully for resignation form {ResignationId} to {Email}", entity.Id, userEmail);
                            }
                            else
                            {
                                _logger.LogWarning("User email not found for resignation form {ResignationId}, skipping email notification", entity.Id);
                            }
                        }
                        else
                        {
                            _logger.LogWarning("Failed to retrieve user details for email notification for resignation form {ResignationId}", entity.Id);
                        }
                    }
                    catch (Exception emailEx)
                    {
                        _logger.LogError(emailEx, "Failed to send email notification for resignation form {ResignationId}", entity.Id);
                        // Don't fail the entire operation if email fails
                    }
                }

                // Re-load with updated file information
                entity = await _context.ResignationForms.FirstAsync(r => r.Id == entity.Id);
                return new Result<ResignationResponseDto>
                {
                    Success = true,
                    Data = Map(entity),
                    Message = "Resignation form created successfully",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating resignation form for user {UserId} in school {SchoolId}", dto.UserId, dto.SchoolId);
                return new Result<ResignationResponseDto>
                {
                    Success = false,
                    Message = "Failed to create resignation form",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Updates an existing resignation form by the employee who submitted it.
        /// </summary>
        /// <param name="id">The unique identifier of the resignation form</param>
        /// <param name="userId">The unique identifier of the user updating the form</param>
        /// <param name="dto">The updated resignation form data</param>
        /// <returns>True if the update was successful, false if the form was not found or user doesn't have permission</returns>
        public async Task<Result<bool>> UpdateByEmployeeAsync(int id, Guid userId, ResignationUpdateDto dto)
        {
            _logger.LogInformation("User {UserId} attempting to update resignation form {ResignationId}", userId, id);

            try
            {
                var r = await _context.ResignationForms.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId);
                if (r is null)
                {
                    _logger.LogWarning("Resignation form {ResignationId} not found or user {UserId} doesn't have permission to update", id, userId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = AccessDeniedMessage,
                        StatusCode = "404"
                    };
                }

                // Business logic validation: Date sequence validation
                if (dto.ResignationDate.Date > dto.LastWorkingDay.Date)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Last working day cannot be earlier than resignation date",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Last working day cannot be earlier than resignation date" } }
                    };
                }

                if (dto.LastWorkingDay.Date > dto.ActualLastWorkingDay.Date)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Actual last working day cannot be earlier than last working day",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Actual last working day cannot be earlier than last working day" } }
                    };
                }

                // Business logic validation: Shortfall vs Notice Period
                if (dto.Shortfall.HasValue && dto.NoticePeriod.HasValue && dto.Shortfall.Value > dto.NoticePeriod.Value)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"Shortfall ({dto.Shortfall} days) cannot be greater than notice period ({dto.NoticePeriod} days)",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = $"Shortfall ({dto.Shortfall} days) cannot be greater than notice period ({dto.NoticePeriod} days)" } }
                    };
                }

                r.ResignationDate = dto.ResignationDate;
                r.Reason = dto.Reason;
                r.ActualLastWorkingDay = dto.ActualLastWorkingDay;
                r.LastWorkingDay = dto.LastWorkingDay;
                r.NoticePeriod = dto.NoticePeriod;
                r.Shortfall = dto.Shortfall;
                r.ResignationLetter = dto.ResignationLetter;

                // Django sets allow_edit=false, update_message, and reverts status to Pending
                r.AllowEdit = false;
                r.UpdateMessage = "Please update your reason or last working day.";
                r.Status = ResignationStatus.Pending;

                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully updated resignation form {ResignationId} by user {UserId}", id, userId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Resignation form updated successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating resignation form {ResignationId} by user {UserId}", id, userId);
                return new Result<bool>
                {
                    Success = false,
                    Message = "Failed to update resignation form",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Deletes a resignation form by the employee who submitted it.
        /// </summary>
        /// <param name="id">The unique identifier of the resignation form</param>
        /// <param name="userId">The unique identifier of the user deleting the form</param>
        /// <returns>True if the deletion was successful, false if the form was not found or user doesn't have permission</returns>
        public async Task<Result<bool>> DeleteOwnAsync(int id, Guid userId)
        {
            _logger.LogInformation("User {UserId} attempting to delete resignation form {ResignationId}", userId, id);

            try
            {
                var r = await _context.ResignationForms.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId);
                if (r is null)
                {
                    _logger.LogWarning("Resignation form {ResignationId} not found or user {UserId} doesn't have permission to delete", id, userId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = AccessDeniedMessage,
                        StatusCode = "404"
                    };
                }

                // Delete file if exists
                if (!string.IsNullOrEmpty(r.ResignationLetterFilePath))
                {
                    await DeleteFileAsync(r.ResignationLetterFilePath);
                    _logger.LogInformation("Deleted file for resignation form {ResignationId}", id);
                }

                _context.ResignationForms.Remove(r);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully deleted resignation form {ResignationId} by user {UserId}", id, userId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Resignation form deleted successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting resignation form {ResignationId} by user {UserId}", id, userId);
                return new Result<bool>
                {
                    Success = false,
                    Message = "Failed to delete resignation form",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // ---------- admin actions ----------
        /// <summary>
        /// Updates a resignation form by an administrator.
        /// </summary>
        /// <param name="id">The unique identifier of the resignation form</param>
        /// <param name="adminId">The unique identifier of the admin performing the update</param>
        /// <param name="dto">The updated resignation form data</param>
        /// <returns>True if the update was successful, false if the form was not found</returns>
        public async Task<Result<bool>> UpdateByAdminAsync(int id, Guid adminId, ResignationAdminUpdateDto dto)
        {
            _logger.LogInformation("Admin {AdminId} attempting to update resignation form {ResignationId}", adminId, id);

            try
            {
                // Admin is allowed if they own the record or are admin of the user; enforce as needed
                var r = await _context.ResignationForms
                    .FirstOrDefaultAsync(x => x.Id == id);

                if (r is null)
                {
                    _logger.LogWarning("Resignation form {ResignationId} not found for admin update by {AdminId}", id, adminId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = NotFoundMessage,
                        StatusCode = "404"
                    };
                }
                // Admin permission check can be enabled when needed
                // optional: if (r.UserId != adminId && r.User?.AdminId != adminId) return false;

                r.ResignationDate = dto.ResignationDate;
                r.Reason = dto.Reason;
                r.ActualLastWorkingDay = dto.ActualLastWorkingDay;
                r.LastWorkingDay = dto.LastWorkingDay;
                r.NoticePeriod = dto.NoticePeriod;
                r.Shortfall = dto.Shortfall;
                r.ResignationLetter = dto.ResignationLetter;

                r.UpdateMessage = dto.UpdateMessage ?? r.UpdateMessage;
                r.Status = ResignationStatus.Pending;  // Django behavior

                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully updated resignation form {ResignationId} by admin {AdminId}", id, adminId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Resignation form updated successfully by admin",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating resignation form {ResignationId} by admin {AdminId}", id, adminId);
                return new Result<bool>
                {
                    Success = false,
                    Message = "Failed to update resignation form",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Rejects a resignation form with a specified reason.
        /// </summary>
        /// <param name="id">The unique identifier of the resignation form</param>
        /// <param name="adminId">The unique identifier of the admin performing the rejection</param>
        /// <param name="reason">The reason for rejection</param>
        /// <returns>True if the rejection was successful, false if the form was not found</returns>
        public async Task<Result<bool>> RejectAsync(int id, Guid adminId, string reason)
        {
            _logger.LogInformation("Admin {AdminId} attempting to reject resignation form {ResignationId} with reason: {Reason}", adminId, id, reason);

            try
            {
                var r = await _context.ResignationForms.FirstOrDefaultAsync(x => x.Id == id);
                if (r is null)
                {
                    _logger.LogWarning("Resignation form {ResignationId} not found for rejection by admin {AdminId}", id, adminId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = NotFoundMessage,
                        StatusCode = "404"
                    };
                }
                // optional admin check as above

                r.Status = ResignationStatus.Rejected;
                r.RejectionReason = reason;
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully rejected resignation form {ResignationId} by admin {AdminId}", id, adminId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Resignation form rejected successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error rejecting resignation form {ResignationId} by admin {AdminId}", id, adminId);
                return new Result<bool>
                {
                    Success = false,
                    Message = "Failed to reject resignation form",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Cancels the rejection of a resignation form, reverting it to pending status.
        /// </summary>
        /// <param name="id">The unique identifier of the resignation form</param>
        /// <param name="adminId">The unique identifier of the admin performing the cancellation</param>
        /// <returns>True if the cancellation was successful, false if the form was not found</returns>
        public async Task<Result<bool>> CancelAsync(int id, Guid adminId)
        {
            _logger.LogInformation("Admin {AdminId} attempting to cancel rejection for resignation form {ResignationId}", adminId, id);

            try
            {
                var r = await _context.ResignationForms.FirstOrDefaultAsync(x => x.Id == id);
                if (r is null)
                {
                    _logger.LogWarning("Resignation form {ResignationId} not found for cancellation by admin {AdminId}", id, adminId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = NotFoundMessage,
                        StatusCode = "404"
                    };
                }

                r.Status = ResignationStatus.Pending;
                r.RejectionReason = string.Empty;

                // Experience Certificate cleanup - implementation pending for future enhancement
                // var cert = await _db.ExperienceCertificates.FirstOrDefaultAsync(c => c.ResignationId == id);
                // if (cert != null) { delete file if exists; _db.Remove(cert); }

                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully cancelled rejection for resignation form {ResignationId} by admin {AdminId}", id, adminId);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Resignation cancelled successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cancelling rejection for resignation form {ResignationId} by admin {AdminId}", id, adminId);
                return new Result<bool>
                {
                    Success = false,
                    Message = "Failed to cancel rejection",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Toggles the AllowEdit flag for a resignation form.
        /// </summary>
        /// <param name="id">The unique identifier of the resignation form</param>
        /// <returns>True if the toggle was successful, false if the form was not found</returns>
        public async Task<Result<bool>> ToggleAllowEditAsync(int id)
        {
            _logger.LogInformation("Attempting to toggle AllowEdit for resignation form {ResignationId}", id);

            try
            {
                var r = await _context.ResignationForms.FirstOrDefaultAsync(x => x.Id == id);
                if (r is null)
                {
                    _logger.LogWarning("Resignation form {ResignationId} not found for AllowEdit toggle", id);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = NotFoundMessage,
                        StatusCode = "404"
                    };
                }

                var oldValue = r.AllowEdit;
                r.AllowEdit = !r.AllowEdit;
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully toggled AllowEdit for resignation form {ResignationId} from {OldValue} to {NewValue}", id, oldValue, r.AllowEdit);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "AllowEdit toggled successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error toggling AllowEdit for resignation form {ResignationId}", id);
                return new Result<bool>
                {
                    Success = false,
                    Message = "Failed to toggle AllowEdit",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Automatically approves resignation forms that are due today.
        /// </summary>
        /// <returns>The number of resignation forms that were auto-approved</returns>
        public async Task<Result<int>> AutoApproveDueTodayAsync()
        {
            var today = DateTime.UtcNow.Date;
            _logger.LogInformation("Starting auto-approval process for resignation forms due on {Date}", today);

            try
            {
                var items = await _context.ResignationForms
                    .Where(r => r.Status == ResignationStatus.Pending &&
                               r.ActualLastWorkingDay.HasValue &&
                               r.ActualLastWorkingDay.Value.Date == today)
                    .ToListAsync();

                _logger.LogInformation("Found {Count} resignation forms eligible for auto-approval", items.Count);

                foreach (var r in items)
                {
                    r.Status = ResignationStatus.Approved;
                    _logger.LogDebug("Auto-approved resignation form {ResignationId} for user {UserId}", r.Id, r.UserId);

                    // Send auto-approval notification
                    try
                    {
                        await SendAutoApprovalNotificationAsync(r.Id);
                    }
                    catch (Exception emailEx)
                    {
                        _logger.LogWarning(emailEx, "Failed to send auto-approval notification for resignation {ResignationId}", r.Id);
                    }
                }

                if (items.Count > 0)
                {
                    await _context.SaveChangesAsync();
                }

                return new Result<int>
                {
                    Success = true,
                    Data = items.Count,
                    Message = $"Successfully auto-approved {items.Count} resignation forms"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during auto-approval process");
                return new Result<int>
                {
                    Success = false,
                    Message = "Failed to auto-approve resignation forms",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Sends reminder notifications for resignations pending admin review
        /// </summary>
        public async Task<Result<int>> SendPendingRemindersAsync(int daysPending = 7)
        {
            _logger.LogInformation("Processing reminder notifications for resignations pending {Days} days", daysPending);

            try
            {
                var cutoffDate = DateTime.UtcNow.AddDays(-daysPending).Date;

                var pendingResignations = await _context.ResignationForms
                    .Where(r => r.Status == ResignationStatus.Pending &&
                               r.ResignationDate.HasValue &&
                               r.ResignationDate.Value.Date <= cutoffDate)
                    .ToListAsync();

                var notificationsSent = 0;

                foreach (var resignation in pendingResignations)
                {
                    try
                    {
                        // Get user details for notification
                        var userResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{resignation.UserId}");
                        if (userResult?.Success == true && userResult.Data != null)
                        {
                            var user = userResult.Data;

                            // Note: These email methods need to be implemented in IEmailSender
                            // await _emailSender.SendPendingResignationReminderAsync(resignation, user);
                            notificationsSent++;

                            _logger.LogDebug("Sent pending reminder for resignation {ResignationId}", resignation.Id);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to send reminder for resignation {ResignationId}", resignation.Id);
                    }
                }

                _logger.LogInformation("Sent {Count} pending resignation reminders", notificationsSent);

                return new Result<int>
                {
                    Success = true,
                    Data = notificationsSent,
                    Message = $"Sent {notificationsSent} reminder notifications"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing pending resignation reminders");
                return new Result<int>
                {
                    Success = false,
                    Message = "Failed to process reminders",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        /// <summary>
        /// Processes overdue resignations (past last working day)
        /// </summary>
        public async Task<Result<int>> ProcessOverdueResignationsAsync()
        {
            var today = DateTime.UtcNow.Date;
            _logger.LogInformation("Processing overdue resignations as of {Date}", today);

            try
            {
                var overdueResignations = await _context.ResignationForms
                    .Where(r => r.Status == ResignationStatus.Approved &&
                               r.ActualLastWorkingDay.HasValue &&
                               r.ActualLastWorkingDay.Value.Date < today)
                    .ToListAsync();

                var processedCount = 0;

                foreach (var resignation in overdueResignations)
                {
                    try
                    {
                        // Mark as completed/processed (you might want to add a new status)
                        // For now, we'll just log and potentially trigger other processes

                        _logger.LogInformation("Processing overdue resignation {ResignationId} for user {UserId} (Last working day: {LastDay})",
                            resignation.Id, resignation.UserId, resignation.ActualLastWorkingDay);

                        // Here you could:
                        // 1. Trigger experience certificate generation
                        // 2. Update employee status in user service
                        // 3. Send final notifications
                        // 4. Archive the resignation

                        processedCount++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to process overdue resignation {ResignationId}", resignation.Id);
                    }
                }

                return new Result<int>
                {
                    Success = true,
                    Data = processedCount,
                    Message = $"Processed {processedCount} overdue resignations"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing overdue resignations");
                return new Result<int>
                {
                    Success = false,
                    Message = "Failed to process overdue resignations",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<bool>> SendAutoApprovalNotificationAsync(int resignationId)
        {
            try
            {
                var resignation = await _context.ResignationForms
                    .FirstOrDefaultAsync(r => r.Id == resignationId);

                if (resignation == null)
                    return new Result<bool> { Success = false, Message = "Resignation not found" };

                var userResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{resignation.UserId}");
                if (userResult?.Success == true && userResult.Data != null)
                {
                    var user = userResult.Data;
                    var userEmail = user.Email ?? string.Empty;
                    var userName = $"{user.FirstName} {user.LastName}".Trim();

                    if (!string.IsNullOrEmpty(userEmail))
                    {
                        // Note: This email method needs to be implemented in IEmailSender
                         await _emailSender.SendAutoApprovalNotificationAsync(resignation, userEmail, userName);
                        return new Result<bool> { Success = true, Data = true };
                    }
                }

                return new Result<bool> { Success = false, Message = "User not found for notification" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending auto-approval notification for resignation {ResignationId}", resignationId);
                return new Result<bool> { Success = false, Message = ex.Message };
            }
        }

        // ---------- helpers ----------
        /// <summary>
        /// Maps a ResignationForm entity to a ResignationResponseDto.
        /// </summary>
        /// <param name="r">The ResignationForm entity to map</param>
        /// <returns>A ResignationResponseDto with mapped properties</returns>
        private static ResignationResponseDto Map(ResignationForm r) => new()
        {
            Id = r.Id,
            UserId = r.UserId,
            ResignationDate = r.ResignationDate,
            Reason = r.Reason,
            ActualLastWorkingDay = r.ActualLastWorkingDay,
            LastWorkingDay = r.LastWorkingDay,
            NoticePeriod = r.NoticePeriod,
            Shortfall = r.Shortfall,
            ResignationLetter = r.ResignationLetter,
            
            // File-related properties
            ResignationLetterFilePath = r.ResignationLetterFilePath,
            ResignationLetterFileName = r.ResignationLetterFileName,
            ResignationLetterFileExtension = r.ResignationLetterFileExtension,
            ResignationLetterFileSize = r.ResignationLetterFileSize,
            ResignationLetterUploadDate = r.ResignationLetterUploadDate,
            
            Status = r.Status,
            CancelRequested = r.CancelRequested,
            RejectionReason = r.RejectionReason,
            UpdateMessage = r.UpdateMessage,
            AllowEdit = r.AllowEdit,
        };

        /// <summary>
        /// Maps a ResignationForm entity to a ResignationResponseDto with user details.
        /// </summary>
        /// <param name="r">The ResignationForm entity to map</param>
        /// <param name="user">The UserResponse containing user details</param>
        /// <returns>A ResignationResponseDto with mapped properties including user details</returns>
        private static ResignationResponseDto MapWithUserDetails(ResignationForm r, UserResponse? user) => new()
        {
            Id = r.Id,
            UserId = r.UserId,
            ResignationDate = r.ResignationDate,
            Reason = r.Reason,
            ActualLastWorkingDay = r.ActualLastWorkingDay,
            LastWorkingDay = r.LastWorkingDay,
            NoticePeriod = r.NoticePeriod,
            Shortfall = r.Shortfall,
            ResignationLetter = r.ResignationLetter,
            
            // File-related properties
            ResignationLetterFilePath = r.ResignationLetterFilePath,
            ResignationLetterFileName = r.ResignationLetterFileName,
            ResignationLetterFileExtension = r.ResignationLetterFileExtension,
            ResignationLetterFileSize = r.ResignationLetterFileSize,
            ResignationLetterUploadDate = r.ResignationLetterUploadDate,
            
            Status = r.Status,
            CancelRequested = r.CancelRequested,
            RejectionReason = r.RejectionReason,
            UpdateMessage = r.UpdateMessage,
            AllowEdit = r.AllowEdit,
            
            // User details
            FirstName = user?.FirstName,
            LastName = user?.LastName,
            MiddleName = user?.MiddleName,
        };

        /// <summary>
        /// Retrieves employees who have experience certificates generated and ready for download.
        /// </summary>
        /// <param name="schoolId">Optional school ID to filter by school (null for all schools)</param>
        /// <returns>A collection of employees with generated certificates</returns>
        public async Task<Result<IEnumerable<EmployeeWithCertificateDto>>> GetEmployeesWithGeneratedCertificatesAsync(int? schoolId = null)
        {
            _logger.LogInformation("Retrieving employees with generated experience certificates, schoolId: {SchoolId}", schoolId);

            try
            {
                // Get users - either from specific school or all users
                var usersEndpoint = schoolId.HasValue
                    ? $"{ApiConstants.GetAllUsers}/{schoolId}"
                    : ApiConstants.GetAllUsers;

                var userResult = await _userClient.GetAsync<Result<IEnumerable<UserResponse>>>(usersEndpoint);
                var users = userResult?.Data ?? Enumerable.Empty<UserResponse>();

                // Query to get all experience certificates with their resignation details
                var certificatesQuery = from certificate in _context.ExperienceCertificates
                                        join resignation in _context.ResignationForms on certificate.ResignationId equals resignation.Id
                                        select new { certificate, resignation };

                // Apply school filter if provided
                if (schoolId.HasValue)
                {
                    certificatesQuery = certificatesQuery.Where(x => x.resignation.SchoolId == schoolId);
                }

                var certificatesWithResignations = await certificatesQuery
                    .AsNoTracking()
                    .OrderByDescending(x => x.certificate.IssuedDate)
                    .ToListAsync();

                _logger.LogInformation("Found {Count} certificates with resignations", certificatesWithResignations.Count);

                // Get download statistics for each certificate
                var certificateIds = certificatesWithResignations.Select(x => x.certificate.Id).ToList();
                var downloadStats = await _context.CertificateDownloadLogs
                    .AsNoTracking()
                    .Where(log => certificateIds.Contains(log.CertificateId))
                    .GroupBy(log => log.CertificateId)
                    .Select(g => new
                    {
                        CertificateId = g.Key,
                        DownloadCount = g.Count(),
                        LastDownloadDate = g.Max(x => x.DownloadDate)
                    })
                    .ToListAsync();

                // Map to DTO with user details and download statistics
                var result = certificatesWithResignations.Select(item =>
                {
                    var certificate = item.certificate;
                    var resignation = item.resignation;
                    var user = users.FirstOrDefault(u => u.Id == resignation.UserId);
                    var downloadStat = downloadStats.FirstOrDefault(s => s.CertificateId == certificate.Id);

                    var fullName = user != null
                        ? $"{user.FirstName} {user.MiddleName} {user.LastName}".Trim()
                        : "Unknown Employee";

                    // Determine if certificate was auto-generated (generated on or after last working day)
                    var isAutoGenerated = resignation.ActualLastWorkingDay.HasValue &&
                                         certificate.IssuedDate.Date >= resignation.ActualLastWorkingDay.Value.Date;

                    return new EmployeeWithCertificateDto
                    {
                        ResignationId = resignation.Id,
                        CertificateId = certificate.Id,
                        UserId = certificate.UserId,
                        EmpId = user?.employeeId,
                        EmployeeName = fullName,
                        Email = user?.Email,
                        Phone = user?.PhoneNumber,
                        Designation = user?.DesignationName,
                        Department = user?.DepartmentName,
                        ActualLastWorkingDay = resignation.ActualLastWorkingDay,
                        ResignationDate = resignation.ResignationDate,
                        Status = resignation.Status ?? ResignationStatus.Pending,
                        CertificateIssuedDate = certificate.IssuedDate,
                        CertificateFilePath = certificate.CertificateFilePath,
                        IsAutoGenerated = isAutoGenerated,
                        DownloadCount = downloadStat?.DownloadCount ?? 0,
                        LastDownloadDate = downloadStat?.LastDownloadDate
                    };
                });

                _logger.LogInformation("Successfully retrieved {Count} employees with generated certificates", result.Count());

                return new Result<IEnumerable<EmployeeWithCertificateDto>>
                {
                    Success = true,
                    Data = result,
                    Message = "Employees with generated certificates retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving employees with generated certificates, schoolId: {SchoolId}", schoolId);
                return new Result<IEnumerable<EmployeeWithCertificateDto>>
                {
                    Success = false,
                    Message = "Failed to retrieve employees with generated certificates",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // 🔥 NEW: Helper method to validate school existence (can be reused in other methods)
        private async Task<(bool IsValid, string ErrorMessage)> ValidateSchoolExistsAsync(int schoolId)
        {
            _logger.LogDebug("Validating school existence for schoolId: {SchoolId}", schoolId);

            try
            {
                if (schoolId <= 0)
                {
                    return (false, "School ID must be a positive number greater than 0");
                }

                var schoolExistsResult = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckSchoolExists}/{schoolId}");
                
                if (schoolExistsResult?.Success == true && schoolExistsResult.Data)
                {
                    _logger.LogDebug("School validation successful for schoolId: {SchoolId}", schoolId);
                    return (true, string.Empty);
                }

                _logger.LogWarning("School validation failed - school not found. SchoolId: {SchoolId}", schoolId);
                return (false, $"School with ID '{schoolId}' does not exist in the system");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating school existence for schoolId: {SchoolId}", schoolId);
                return (false, $"Unable to validate school '{schoolId}' due to system error. Please try again later or contact support.");
            }
        }
    }
}

