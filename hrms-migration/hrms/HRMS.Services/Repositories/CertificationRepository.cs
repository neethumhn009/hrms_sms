using HRMS.Entity.DTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using HRMS.Services.Common.Constant;
using HRMS.Services.Common.Behaviors;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using System.Text.RegularExpressions;
using HRMS.Services.Common;

namespace HRMS.Services.Repositories
{
    public class CertificationRepository : ICertificationRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly IGenericUserClientRepository _userClient;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<CertificationRepository> _logger;

        // Business rules constants
        private const int MaxCertificationsPerUser = 5;
        private const int MaxFileSizeMB = 5;
        private const long MaxTotalStoragePerUserMB = 25;
        private const int MaxCertificationsPerCourseType = 3;
        private const int MaxUploadsPerHour = 10; // Increased from 2 to 10
        private const int MinTitleLength = 3;
        private const int MaxTitleLength = 150;

        // File validation constants
        private static readonly string[] AllowedFileTypes = new[] 
        { 
            "application/pdf",
            "image/jpeg",
            "image/jpg", 
            "image/png"
        };

        private static readonly string[] AllowedExtensions = new[] 
        { 
            ".pdf",
            ".jpg",
            ".jpeg",
            ".png"
        };

        public CertificationRepository(ApplicationDbContext context, IGenericUserClientRepository userClient, IWebHostEnvironment env, ILogger<CertificationRepository> logger)
        {
            _context = context;
            _userClient = userClient ?? throw new ArgumentNullException(nameof(userClient));
            _env = env;
            _logger = logger;
        }

        // BASIC CRUD OPERATIONS WITH RESULT WRAPPER

        public async Task<Result<IEnumerable<Certification>>> GetAllAsync()
        {
            _logger.LogInformation("Retrieving all certifications");

            try
            {
                var certifications = await _context.Certifications.AsNoTracking()
                    .OrderByDescending(c => c.UploadedAtUtc).ToListAsync();

                _logger.LogInformation("Successfully retrieved {Count} certifications", certifications.Count);

                return new Result<IEnumerable<Certification>>
                {
                    Success = true,
                    Data = certifications,
                    Message = "Certifications retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving certifications");

                return new Result<IEnumerable<Certification>>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving certifications: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<IEnumerable<Certification>>> GetByUserAsync(Guid userId)
        {
            _logger.LogInformation("Retrieving certifications for user {UserId}", userId);

            try
            {
                // Validate user exists
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.IsValid)
                {
                    _logger.LogWarning("User validation failed for user {UserId}: {ErrorMessage}", userId, userValidation.ErrorMessage);

                    return new Result<IEnumerable<Certification>>
                    {
                        Success = false,
                        Data = null,
                        Message = userValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                var certifications = await _context.Certifications.AsNoTracking()
                    .Where(c => c.UserId == userId)
                    .OrderByDescending(c => c.UploadedAtUtc).ToListAsync();

                _logger.LogInformation("Successfully retrieved {Count} certifications for user {UserId}", certifications.Count, userId);

                return new Result<IEnumerable<Certification>>
                {
                    Success = true,
                    Data = certifications,
                    Message = "User certifications retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving certifications for user {UserId}", userId);

                return new Result<IEnumerable<Certification>>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving user certifications: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<Certification?>> GetByIdAsync(int id)
        {
            _logger.LogInformation("Retrieving certification with ID {CertificationId}", id);

            try
            {
                var certification = await _context.Certifications.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == id);

                if (certification == null)
                {
                    _logger.LogWarning("Certification with ID {CertificationId} not found", id);

                    return new Result<Certification?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Certification not found",
                        StatusCode = "404"
                    };
                }

                _logger.LogInformation("Successfully retrieved certification with ID {CertificationId}", id);

                return new Result<Certification?>
                {
                    Success = true,
                    Data = certification,
                    Message = "Certification retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving certification with ID {CertificationId}", id);

                return new Result<Certification?>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving certification: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<bool>> DeleteAsync(int id)
        {
            _logger.LogInformation("Deleting certification with ID {CertificationId}", id);

            try
            {
                var existing = await _context.Certifications.FindAsync(id);
                if (existing == null)
                {
                    _logger.LogWarning("Certification with ID {CertificationId} not found for deletion", id);

                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Certification not found",
                        StatusCode = "404"
                    };
                }

                _context.Certifications.Remove(existing);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully deleted certification with ID {CertificationId}", id);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Certification deleted successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting certification with ID {CertificationId}", id);

                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Error deleting certification: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<Certification?>> VerifyAsync(int id, Guid userId, Guid adminId, string? verifierName)
        {
            _logger.LogInformation("Verifying certification {CertificationId} for user {UserId} by admin {AdminId}", id, userId, adminId);

            try
            {
                // Validate admin user
                var adminValidation = await ValidateAdminUserAsync(adminId);
                if (!adminValidation.IsValid)
                {
                    _logger.LogWarning("Admin validation failed for admin {AdminId}: {ErrorMessage}", adminId, adminValidation.ErrorMessage);

                    return new Result<Certification?>
                    {
                        Success = false,
                        Data = null,
                        Message = adminValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                // Validate regular user
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.IsValid)
                {
                    _logger.LogWarning("User validation failed for user {UserId}: {ErrorMessage}", userId, userValidation.ErrorMessage);

                    return new Result<Certification?>
                    {
                        Success = false,
                        Data = null,
                        Message = userValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                var entity = await _context.Certifications.FindAsync(id);
                if (entity == null)
                {
                    _logger.LogWarning("Certification with ID {CertificationId} not found for verification", id);

                    return new Result<Certification?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Certification not found",
                        StatusCode = "404"
                    };
                }

                if (entity.UserId != userId)
                {
                    _logger.LogWarning("UserId mismatch for certification {CertificationId}. Expected: {ExpectedUserId}, Actual: {ActualUserId}", id, userId, entity.UserId);

                    return new Result<Certification?>
                    {
                        Success = false,
                        Data = null,
                        Message = "UserId mismatch. Cannot verify this certification.",
                        StatusCode = "400"
                    };
                }

                entity.IsVerified = true;
                entity.VerifiedAtUtc = DateTime.UtcNow;
                entity.VerifiedByAdminId = adminId;
                entity.VerifiedBy = string.IsNullOrWhiteSpace(verifierName) ? adminId.ToString() : verifierName;

                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully verified certification {CertificationId} for user {UserId} by admin {AdminId}", id, userId, adminId);

                return new Result<Certification?>
                {
                    Success = true,
                    Data = entity,
                    Message = "Certification verified successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying certification {CertificationId} for user {UserId} by admin {AdminId}", id, userId, adminId);

                return new Result<Certification?>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error verifying certification: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        // COMPREHENSIVE CRUD METHODS WITH RESULT WRAPPER

        public async Task<Result<Certification>> CreateCertificationAsync(CertificationCreateDto dto)
        {
            _logger.LogInformation("Creating certification for user {UserId} with title '{CertificationTitle}' and course type {CourseType}", 
                dto.UserId, dto.CertificationTitle, dto.CourseType);

            try
            {
                // Comprehensive validation
                var validation = await ValidateCreateRequestAsync(dto);
                if (!validation.IsValid)
                {
                    _logger.LogWarning("Certification creation validation failed for user {UserId}: {ErrorMessage}", dto.UserId, validation.ErrorMessage);

                    return new Result<Certification>
                    {
                        Success = false,
                        Data = null,
                        Message = validation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                // Save file
                var filePath = await SaveFileAsync(dto.File);
                _logger.LogInformation("File saved to path: {FilePath} for certification creation", filePath);

                var entity = new Certification
                {
                    UserId = dto.UserId,
                    CourseType = dto.CourseType,
                    CertificationTitle = dto.CertificationTitle.Trim(),
                    FilePath = filePath,
                    OriginalFileName = dto.File.FileName,
                    ContentType = dto.File.ContentType,
                    FileSizeBytes = dto.File.Length,
                    UploadedAtUtc = DateTime.UtcNow
                };

                await _context.Certifications.AddAsync(entity);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully created certification with ID {CertificationId} for user {UserId}", entity.Id, dto.UserId);

                return new Result<Certification>
                {
                    Success = true,
                    Data = entity,
                    Message = "Certification created successfully",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating certification for user {UserId}", dto.UserId);

                return new Result<Certification>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error creating certification: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<Certification?>> UpdateCertificationAsync(int id, CertificationUpdateDto dto)
        {
            _logger.LogInformation("Updating certification with ID {CertificationId}", id);

            try
            {
                var entity = await _context.Certifications.FindAsync(id);
                if (entity == null)
                {
                    _logger.LogWarning("Certification with ID {CertificationId} not found for update", id);

                    return new Result<Certification?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Certification not found",
                        StatusCode = "404"
                    };
                }

                // Comprehensive validation
                var validation = await ValidateUpdateRequestAsync(id, dto, entity.UserId);
                if (!validation.IsValid)
                {
                    _logger.LogWarning("Certification update validation failed for ID {CertificationId}: {ErrorMessage}", id, validation.ErrorMessage);

                    return new Result<Certification?>
                    {
                        Success = false,
                        Data = null,
                        Message = validation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                entity.CourseType = dto.CourseType;
                entity.CertificationTitle = dto.CertificationTitle.Trim();

                // Handle file replacement if provided
                if (dto.NewFile is { Length: > 0 })
                {
                    // Delete old physical file
                    var (oldPhysical, _) = GetPhysicalPath(entity);
                    if (System.IO.File.Exists(oldPhysical))
                    {
                        System.IO.File.Delete(oldPhysical);
                        _logger.LogInformation("Deleted old file: {OldFilePath} for certification {CertificationId}", oldPhysical, id);
                    }

                    // Save new file
                    var newFilePath = await SaveFileAsync(dto.NewFile);
                    _logger.LogInformation("Saved new file: {NewFilePath} for certification {CertificationId}", newFilePath, id);

                    entity.FilePath = newFilePath;
                    entity.OriginalFileName = dto.NewFile.FileName;
                    entity.ContentType = dto.NewFile.ContentType;
                    entity.FileSizeBytes = dto.NewFile.Length;
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully updated certification with ID {CertificationId}", id);

                return new Result<Certification?>
                {
                    Success = true,
                    Data = entity,
                    Message = "Certification updated successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating certification with ID {CertificationId}", id);

                return new Result<Certification?>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error updating certification: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<object>> DeleteWithFileAsync(int id)
        {
            _logger.LogInformation("Deleting certification with file for ID {CertificationId}", id);

            try
            {
                var entity = await _context.Certifications.FindAsync(id);
                if (entity == null)
                {
                    _logger.LogWarning("Certification with ID {CertificationId} not found for deletion", id);

                    return new Result<object>
                    {
                        Success = false,
                        Data = null,
                        Message = "Certification not found",
                        StatusCode = "404"
                    };
                }

                var freedStorage = entity.FileSizeBytes;

                // Delete physical file
                var (physical, _) = GetPhysicalPath(entity);
                if (System.IO.File.Exists(physical))
                {
                    System.IO.File.Delete(physical);
                    _logger.LogInformation("Deleted physical file: {FilePath} for certification {CertificationId}", physical, id);
                }

                // Delete database record
                _context.Certifications.Remove(entity);
                await _context.SaveChangesAsync();

                var freedStorageMB = Math.Round(freedStorage / (1024.0 * 1024.0), 2);

                _logger.LogInformation("Successfully deleted certification {CertificationId} and freed {FreedStorageMB}MB storage", id, freedStorageMB);
                
                return new Result<object>
                {
                    Success = true,
                    Data = new
                    {
                        Message = "Certification deleted successfully.",
                        FreedStorageMB = freedStorageMB,
                        FreedStorageBytes = freedStorage
                    },
                    Message = "Certification and associated file deleted successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting certification with file for ID {CertificationId}", id);

                return new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error deleting certification with file: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        // ENHANCED VERIFICATION METHOD WITH RESULT WRAPPER
        public async Task<Result<Certification?>> VerifyCertificationAsync(int id, Guid userId, Guid adminId, string? verifierName = null)
        {
            _logger.LogInformation("Enhanced verification for certification {CertificationId} by admin {AdminId}", id, adminId);

            try
            {
                // Validate admin user using common validation
                var adminValidation = await ValidateAdminUserAsync(adminId);
                if (!adminValidation.IsValid)
                {
                    _logger.LogWarning("Admin validation failed for admin {AdminId}: {ErrorMessage}", adminId, adminValidation.ErrorMessage);

                    return new Result<Certification?>
                    {
                        Success = false,
                        Data = null,
                        Message = adminValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                // Validate regular user
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.IsValid)
                {
                    _logger.LogWarning("User validation failed for user {UserId}: {ErrorMessage}", userId, userValidation.ErrorMessage);

                    return new Result<Certification?>
                    {
                        Success = false,
                        Data = null,
                        Message = userValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                // Perform verification
                var result = await VerifyAsync(id, userId, adminId, verifierName);
                return result; // VerifyAsync already returns Result<Certification?>
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during enhanced certification verification for ID {CertificationId}", id);

                return new Result<Certification?>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error during certification verification: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        // FILE OPERATIONS WITH RESULT WRAPPER

        public async Task<Result<(string physical, string? contentType)>> GetFileForViewAsync(int id)
        {
            _logger.LogInformation("Getting file for view for certification {CertificationId}", id);

            try
            {
                var entityResult = await GetByIdAsync(id);
                if (!entityResult.Success || entityResult.Data == null)
                {
                    _logger.LogWarning("Certification {CertificationId} not found for file view", id);

                    return new Result<(string physical, string? contentType)>
                    {
                        Success = false,
                        Data = (string.Empty, null),
                        Message = "Certification not found",
                        StatusCode = "404"
                    };
                }
                
                var (physical, contentType) = GetPhysicalPath(entityResult.Data);
                if (!System.IO.File.Exists(physical))
                {
                    _logger.LogWarning("Physical file not found for certification {CertificationId} at path: {FilePath}", id, physical);

                    return new Result<(string physical, string? contentType)>
                    {
                        Success = false,
                        Data = (string.Empty, null),
                        Message = "File not found on disk",
                        StatusCode = "404"
                    };
                }

                _logger.LogInformation("Successfully retrieved file path for view for certification {CertificationId}", id);

                return new Result<(string physical, string? contentType)>
                {
                    Success = true,
                    Data = (physical, contentType),
                    Message = "File path retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving file for view for certification {CertificationId}", id);

                return new Result<(string physical, string? contentType)>
                {
                    Success = false,
                    Data = (string.Empty, null),
                    Message = $"Error retrieving file for view: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<(byte[] content, string? contentType, string fileName)?>> GetFileForDownloadAsync(int id)
        {
            _logger.LogInformation("Getting file for download for certification {CertificationId}", id);

            try
            {
                var entityResult = await GetByIdAsync(id);
                if (!entityResult.Success || entityResult.Data == null)
                {
                    _logger.LogWarning("Certification {CertificationId} not found for file download", id);

                    return new Result<(byte[] content, string? contentType, string fileName)?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Certification not found",
                        StatusCode = "404"
                    };
                }
                
                var (physical, contentType) = GetPhysicalPath(entityResult.Data);
                if (!System.IO.File.Exists(physical))
                {
                    _logger.LogWarning("Physical file not found for certification {CertificationId} at path: {FilePath}", id, physical);

                    return new Result<(byte[] content, string? contentType, string fileName)?>
                    {
                        Success = false,
                        Data = null,
                        Message = "File not found on disk",
                        StatusCode = "404"
                    };
                }
                
                var bytes = await System.IO.File.ReadAllBytesAsync(physical);
                var fileData = (bytes, contentType, entityResult.Data.OriginalFileName);

                _logger.LogInformation("Successfully retrieved file for download for certification {CertificationId}, file size: {FileSize} bytes", id, bytes.Length);

                return new Result<(byte[] content, string? contentType, string fileName)?>
                {
                    Success = true,
                    Data = fileData,
                    Message = "File retrieved for download successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving file for download for certification {CertificationId}", id);

                return new Result<(byte[] content, string? contentType, string fileName)?>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving file for download: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        // STATISTICS AND UTILITY METHODS WITH RESULT WRAPPER

        public async Task<Result<object>> GetUserStatsAsync(Guid userId)
        {
            _logger.LogInformation("Getting user statistics for user {UserId}", userId);

            try
            {
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.IsValid)
                {
                    _logger.LogWarning("User validation failed for statistics request for user {UserId}: {ErrorMessage}", userId, userValidation.ErrorMessage);

                    return new Result<object>
                    {
                        Success = false,
                        Data = null,
                        Message = userValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                var certificationsResult = await GetByUserAsync(userId);
                if (!certificationsResult.Success)
                {
                    return new Result<object>
                    {
                        Success = false,
                        Data = null,
                        Message = certificationsResult.Message,
                        StatusCode = certificationsResult.StatusCode
                    };
                }

                var certifications = certificationsResult.Data;
                var totalStorageBytes = certifications.Sum(c => c.FileSizeBytes);
                var totalStorageMB = totalStorageBytes / (1024.0 * 1024.0);

                var stats = new
                {
                    TotalCertifications = certifications.Count(),
                    MaxAllowed = MaxCertificationsPerUser,
                    RemainingSlots = Math.Max(0, MaxCertificationsPerUser - certifications.Count()),
                    TotalStorageBytes = totalStorageBytes,
                    TotalStorageMB = Math.Round(totalStorageMB, 2),
                    MaxTotalStorageMB = MaxTotalStoragePerUserMB,
                    RemainingStorageMB = Math.Max(0, MaxTotalStoragePerUserMB - totalStorageMB),
                    CanUploadMore = certifications.Count() < MaxCertificationsPerUser && totalStorageMB < MaxTotalStoragePerUserMB,
                    CertificationsByType = certifications
                        .GroupBy(c => c.CourseType)
                        .Select(g => new { CourseType = g.Key.ToString(), Count = g.Count() })
                        .ToList(),
                    Certifications = certifications.Select(c => new
                    {
                        c.Id,
                        c.CertificationTitle,
                        CourseType = c.CourseType.ToString(),
                        FileSizeMB = Math.Round(c.FileSizeBytes / (1024.0 * 1024.0), 2),
                        c.IsVerified,
                        c.UploadedAtUtc
                    }).ToList()
                };

                _logger.LogInformation("Successfully retrieved statistics for user {UserId}: {TotalCertifications} certifications, {TotalStorageMB}MB storage", 
                    userId, stats.TotalCertifications, stats.TotalStorageMB);

                return new Result<object>
                {
                    Success = true,
                    Data = stats,
                    Message = "User statistics retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user statistics for user {UserId}", userId);

                return new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving user statistics: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<object>> CleanupOldCertificationsAsync(Guid userId)
        {
            _logger.LogInformation("Cleaning up old certifications for user {UserId}", userId);

            try
            {
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.IsValid)
                {
                    _logger.LogWarning("User validation failed for cleanup request for user {UserId}: {ErrorMessage}", userId, userValidation.ErrorMessage);

                    return new Result<object>
                    {
                        Success = false,
                        Data = null,
                        Message = userValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                var userCertificationsResult = await GetByUserAsync(userId);
                if (!userCertificationsResult.Success)
                {
                    return new Result<object>
                    {
                        Success = false,
                        Data = null,
                        Message = userCertificationsResult.Message,
                        StatusCode = userCertificationsResult.StatusCode
                    };
                }

                var userCertifications = userCertificationsResult.Data;
                var oldCertifications = userCertifications
                    .OrderBy(c => c.UploadedAtUtc)
                    .Take(Math.Max(0, userCertifications.Count() - MaxCertificationsPerUser))
                    .ToList();

                _logger.LogInformation("Found {Count} old certifications to cleanup for user {UserId}", oldCertifications.Count, userId);

                var freedStorage = 0L;
                foreach (var cert in oldCertifications)
                {
                    var (physical, _) = GetPhysicalPath(cert);
                    if (System.IO.File.Exists(physical)) 
                    {
                        System.IO.File.Delete(physical);
                        freedStorage += cert.FileSizeBytes;
                        _logger.LogInformation("Deleted file {FilePath} for certification {CertificationId} during cleanup", physical, cert.Id);
                    }
                    
                    await DeleteAsync(cert.Id);
                }

                var freedStorageMB = Math.Round(freedStorage / (1024.0 * 1024.0), 2);

                _logger.LogInformation("Successfully cleaned up {Count} certifications for user {UserId}, freed {FreedStorageMB}MB", 
                    oldCertifications.Count, userId, freedStorageMB);

                return new Result<object>
                {
                    Success = true,
                    Data = new
                    {
                        Message = $"Cleaned up {oldCertifications.Count} old certifications.",
                        FreedStorageMB = freedStorageMB,
                        CleanedCount = oldCertifications.Count,
                        FreedStorageBytes = freedStorage
                    },
                    Message = $"Cleaned up {oldCertifications.Count} old certifications successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cleaning up old certifications for user {UserId}", userId);

                return new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error cleaning up old certifications: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public Result<object> GetValidationRules()
        {
            _logger.LogInformation("Retrieving validation rules");

            try
            {
                var rules = new
                {
                    UserValidation = new
                    {
                        Required = true,
                        Description = "UserId must reference an existing user in the system"
                    },
                    FileLimits = new
                    {
                        MaxCertificationsPerUser = MaxCertificationsPerUser,
                        MaxFileSizeMB = MaxFileSizeMB,
                        MaxTotalStoragePerUserMB = MaxTotalStoragePerUserMB,
                        MaxCertificationsPerCourseType = MaxCertificationsPerCourseType,
                        MaxUploadsPerHour = MaxUploadsPerHour,
                        AllowedFileTypes = AllowedFileTypes,
                        AllowedExtensions = AllowedExtensions
                    },
                    TitleValidation = new
                    {
                        MinLength = MinTitleLength,
                        MaxLength = MaxTitleLength,
                        AllowedCharacters = "Letters, numbers, spaces, hyphens, and periods only"
                    },
                    BusinessRules = new
                    {
                        DuplicatePrevention = "Exact and similar titles not allowed",
                        UniqueCourseTypes = new[] { "Graduation", "PostGraduation", "Doctorate" },
                        RateLimit = $"Maximum {MaxUploadsPerHour} uploads per hour"
                    }
                };

                _logger.LogInformation("Successfully retrieved validation rules");

                return new Result<object>
                {
                    Success = true,
                    Data = rules,
                    Message = "Validation rules retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving validation rules");

                return new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving validation rules: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        // VALIDATION METHODS (keep existing tuple returns for internal validation)
        public async Task<(bool IsValid, string ErrorMessage)> ValidateUserExistsAsync(Guid userId)
        {
            _logger.LogDebug("Validating user existence for user {UserId}", userId);

            if (userId == Guid.Empty)
            {
                _logger.LogWarning("Invalid userId format: empty GUID");
                return (false, "Invalid userId format.");
            }

            try
            {
                var result = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{userId}");
                if (!result.Success || !result.Data)
                {
                    _logger.LogWarning("User {UserId} does not exist in the system", userId);
                    return (false, "Invalid userId. The specified user does not exist.");
                }

                _logger.LogDebug("User {UserId} validation successful", userId);
                return (true, string.Empty);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating user existence for user {UserId}", userId);
                return (false, $"Unable to validate userId due to system error: {ex.Message}");
            }
        }

        public async Task<(bool IsValid, string ErrorMessage)> ValidateAdminUserAsync(Guid adminId)
        {
            _logger.LogDebug("Validating admin user for admin {AdminId}", adminId);

            if (adminId == Guid.Empty)
            {
                _logger.LogWarning("Invalid adminId format: empty GUID");
                return (false, "Invalid adminId format.");
            }

            try
            {
                var result = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{adminId}");
                if (!result.Success || result.Data == null)
                {
                    _logger.LogWarning("Admin {AdminId} does not exist in the system", adminId);
                    return (false, "Invalid adminId. The specified admin does not exist.");
                }

                // Check for required role
                var roles = result.Data.Roles ?? new List<string>();
                if (!roles.Any(r => string.Equals(r, "hrms_admin", StringComparison.OrdinalIgnoreCase)))
                {
                    _logger.LogWarning("Admin {AdminId} does not have required HRMS_ADMIN role. Current roles: {Roles}", 
                        adminId, string.Join(", ", roles));
                    return (false, "The specified adminId does not have the required HRMS_ADMIN role.");
                }

                _logger.LogDebug("Admin {AdminId} validation successful", adminId);
                return (true, string.Empty);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating admin user for admin {AdminId}", adminId);
                return (false, $"Error validating admin user: {ex.Message}");
            }
        }

        // FIELD VALIDATION METHODS (keep existing for internal validation)
        public (bool IsValid, string ErrorMessage) ValidateCertificationTitle(string title)
        {
            _logger.LogDebug("Validating certification title: '{Title}'", title);

            if (string.IsNullOrWhiteSpace(title))
            {
                _logger.LogWarning("Certification title validation failed: title is null or empty");
                return (false, "Certification title is required.");
            }

            var trimmedTitle = title.Trim();
            
            if (trimmedTitle.Length < MinTitleLength || trimmedTitle.Length > MaxTitleLength)
            {
                _logger.LogWarning("Certification title validation failed: length {Length} not in range {MinLength}-{MaxLength}", 
                    trimmedTitle.Length, MinTitleLength, MaxTitleLength);
                return (false, $"Certification title must be between {MinTitleLength} and {MaxTitleLength} characters.");
            }

            if (!Regex.IsMatch(trimmedTitle, @"^[A-Za-z0-9\s\-\.]{3,150}$"))
            {
                _logger.LogWarning("Certification title validation failed: invalid characters in title '{Title}'", trimmedTitle);
                return (false, "Certification title can only contain letters, numbers, spaces, hyphens, and periods.");
            }

            _logger.LogDebug("Certification title validation successful for: '{Title}'", trimmedTitle);
            return (true, string.Empty);
        }

        public (bool IsValid, string ErrorMessage) ValidateFile(IFormFile file)
        {
            _logger.LogDebug("Validating uploaded file: {FileName}, Size: {FileSize}, ContentType: {ContentType}", 
                file?.FileName, file?.Length, file?.ContentType);

            // Check if file is provided
            if (file == null || file.Length == 0)
            {
                _logger.LogWarning("File validation failed: no file provided or file is empty");
                return (false, "File is required.");
            }

            // File size validation
            if (file.Length > MaxFileSizeMB * 1024 * 1024)
            {
                _logger.LogWarning("File validation failed: file size {FileSize} exceeds limit {MaxSizeBytes}", 
                    file.Length, MaxFileSizeMB * 1024 * 1024);
                return (false, $"File size cannot exceed {MaxFileSizeMB}MB.");
            }

            // Content type validation
            if (!AllowedFileTypes.Contains(file.ContentType.ToLower()))
            {
                _logger.LogWarning("File validation failed: invalid content type '{ContentType}'", file.ContentType);
                return (false, "Invalid file type. Only PDF, JPG, and PNG files are allowed for certifications.");
            }

            // File extension validation
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(extension))
            {
                _logger.LogWarning("File validation failed: invalid extension '{Extension}'", extension);
                return (false, "Invalid file extension. Allowed extensions: .pdf, .jpg, .jpeg, .png");
            }

            // File signature validation for security
            if (!IsValidFileSignature(file))
            {
                _logger.LogWarning("File validation failed: file signature does not match extension for file '{FileName}'", file.FileName);
                return (false, "File content does not match the file extension. Please upload a valid certification file.");
            }

            _logger.LogDebug("File validation successful for: {FileName}", file.FileName);
            return (true, string.Empty);
        }

        // BUSINESS RULES VALIDATION METHODS (keep existing for internal validation)
        public async Task<(bool IsValid, string ErrorMessage)> ValidateBusinessRulesForCreateAsync(Guid userId, CourseType courseType, string title, long fileSize)
        {
            _logger.LogDebug("Validating business rules for creating certification for user {UserId}, courseType: {CourseType}, title: '{Title}'", 
                userId, courseType, title);

            var existingCertificationsResult = await GetByUserAsync(userId);
            if (!existingCertificationsResult.Success)
                return (false, existingCertificationsResult.Message);

            var existingCertifications = existingCertificationsResult.Data;

            // 1. Certification limit per user
            if (existingCertifications.Count() >= MaxCertificationsPerUser)
            {
                _logger.LogWarning("Business rule violation: user {UserId} has reached maximum certification limit {MaxLimit}", 
                    userId, MaxCertificationsPerUser);
                return (false, $"Maximum certification limit ({MaxCertificationsPerUser}) reached for this user.");
            }

            // 2. Total storage limit per user
            var currentStorageBytes = existingCertifications.Sum(c => c.FileSizeBytes);
            var currentStorageMB = currentStorageBytes / (1024.0 * 1024.0);
            var newFileSizeMB = fileSize / (1024.0 * 1024.0);

            if (currentStorageMB + newFileSizeMB > MaxTotalStoragePerUserMB)
            {
                _logger.LogWarning("Business rule violation: storage limit would be exceeded for user {UserId}. Current: {CurrentMB}MB, New: {NewMB}MB, Limit: {LimitMB}MB", 
                    userId, currentStorageMB, newFileSizeMB, MaxTotalStoragePerUserMB);
                return (false, $"Total storage limit ({MaxTotalStoragePerUserMB}MB) would be exceeded. Current usage: {currentStorageMB:F2}MB, New file: {newFileSizeMB:F2}MB");
            }

            // 3. Duplicate title prevention — restrict exact-title check to same CourseType only
            var duplicateTitle = existingCertifications.FirstOrDefault(c =>
                c.CourseType == courseType &&
                c.CertificationTitle.Equals(title.Trim(), StringComparison.OrdinalIgnoreCase));
            
            if (duplicateTitle != null)
            {
                _logger.LogWarning("Business rule violation: duplicate title '{Title}' for user {UserId} in course type {CourseType}", title, userId, courseType);
                return (false, "A certification with this exact title already exists for this user in the selected course type.");
            }

            // 4. Similar titles prevention — restrict similarity check to same CourseType only
            var similarTitles = existingCertifications
                .Where(c => c.CourseType == courseType && AreTitlesSimilar(c.CertificationTitle, title.Trim()))
                .ToList();
            if (similarTitles.Any())
            {
                _logger.LogWarning("Business rule violation: similar title '{Title}' for user {UserId} in course type {CourseType}", title, userId, courseType);
                return (false, "A certification with a similar title already exists for this user in the selected course type. Please use a more specific or different title.");
            }

            // 5. Duplicate course type + title combination (defensive - already covered)
            var duplicateCombination = existingCertifications.FirstOrDefault(c => 
                c.CourseType == courseType && 
                c.CertificationTitle.Equals(title.Trim(), StringComparison.OrdinalIgnoreCase));
            
            if (duplicateCombination != null)
            {
                _logger.LogWarning("Business rule violation: duplicate course type + title combination for user {UserId}", userId);
                return (false, $"A certification with the same course type '{courseType}' and title already exists for this user.");
            }

            // 6. Limit certifications per course type
            var sameType = existingCertifications.Where(c => c.CourseType == courseType).ToList();
            if (sameType.Count >= MaxCertificationsPerCourseType)
            {
                _logger.LogWarning("Business rule violation: maximum certifications per course type reached for user {UserId}, courseType: {CourseType}", 
                    userId, courseType);
                return (false, $"Maximum limit of {MaxCertificationsPerCourseType} certifications reached for course type '{courseType}'.");
            }

            // 7. Rate limiting - prevent rapid uploads
            var recentUploads = existingCertifications.Where(c => c.UploadedAtUtc > DateTime.UtcNow.AddHours(-1)).Count();
            if (recentUploads >= MaxUploadsPerHour)
            {
                _logger.LogWarning("Business rule violation: upload rate limit exceeded for user {UserId}. Recent uploads: {RecentCount}", 
                    userId, recentUploads);
                return (false, $"Upload rate limit exceeded. You can only upload {MaxUploadsPerHour} certifications per hour. Please try again later.");
            }

            // 8. Unique course types validation
            var uniqueCourseTypes = new[] { CourseType.Graduation, CourseType.PostGraduation, CourseType.Doctorate };
            if (uniqueCourseTypes.Contains(courseType))
            {
                var existingUniqueType = existingCertifications.FirstOrDefault(c => c.CourseType == courseType);
                if (existingUniqueType != null)
                {
                    _logger.LogWarning("Business rule violation: unique course type already exists for user {UserId}, courseType: {CourseType}", 
                        userId, courseType);
                    return (false, $"Only one certification of type '{courseType}' is allowed per user. Please update the existing certification or choose a different course type.");
                }
            }

            _logger.LogDebug("Business rules validation successful for user {UserId}", userId);
            return (true, string.Empty);
        }

        public async Task<(bool IsValid, string ErrorMessage)> ValidateBusinessRulesForUpdateAsync(int id, Guid userId, CourseType courseType, string title, long? newFileSize = null)
        {
            _logger.LogDebug("Validating business rules for updating certification {CertificationId} for user {UserId}", id, userId);

            var existingCertificationsResult = await GetByUserAsync(userId);
            if (!existingCertificationsResult.Success)
                return (false, existingCertificationsResult.Message);

            var existingCertifications = existingCertificationsResult.Data;
            var otherCertifications = existingCertifications.Where(c => c.Id != id).ToList();

            // Duplicate title prevention (excluding current record) — restrict to same CourseType only
            var duplicateTitle = otherCertifications.FirstOrDefault(c => 
                c.CourseType == courseType &&
                c.CertificationTitle.Equals(title.Trim(), StringComparison.OrdinalIgnoreCase));
            
            if (duplicateTitle != null)
            {
                _logger.LogWarning("Business rule violation on update: duplicate title '{Title}' for user {UserId} in course type {CourseType}", title, userId, courseType);
                return (false, "Another certification with this title already exists for this user in the selected course type.");
            }

            // Duplicate course type + title combination (defensive)
            var duplicateCombination = otherCertifications.FirstOrDefault(c => 
                c.CourseType == courseType && 
                c.CertificationTitle.Equals(title.Trim(), StringComparison.OrdinalIgnoreCase));
            
            if (duplicateCombination != null)
            {
                _logger.LogWarning("Business rule violation on update: duplicate course type + title combination for user {UserId}", userId);
                return (false, $"Another certification with the same course type '{courseType}' and title already exists for this user.");
            }

            // Check unique course types
            var currentCert = existingCertifications.First(c => c.Id == id);
            var uniqueCourseTypes = new[] { CourseType.Graduation, CourseType.PostGraduation, CourseType.Doctorate };
            if (uniqueCourseTypes.Contains(courseType) && currentCert.CourseType != courseType)
            {
                var existingUniqueType = otherCertifications.FirstOrDefault(c => c.CourseType == courseType);
                if (existingUniqueType != null)
                {
                    _logger.LogWarning("Business rule violation on update: unique course type conflict for user {UserId}, courseType: {CourseType}", 
                        userId, courseType);
                    return (false, $"Only one certification of type '{courseType}' is allowed per user.");
                }
            }

            // Storage limit validation when replacing file
            if (newFileSize.HasValue)
            {
                var currentStorageBytes = otherCertifications.Sum(c => c.FileSizeBytes);
                var currentStorageMB = currentStorageBytes / (1024.0 * 1024.0);
                var newFileSizeMB = newFileSize.Value / (1024.0 * 1024.0);

                if (currentStorageMB + newFileSizeMB > MaxTotalStoragePerUserMB)
                {
                    _logger.LogWarning("Business rule violation on update: storage limit would be exceeded for user {UserId}", userId);
                    return (false, $"Total storage limit ({MaxTotalStoragePerUserMB}MB) would be exceeded with the new file.");
                }
            }

            _logger.LogDebug("Business rules validation for update successful for certification {CertificationId}", id);
            return (true, string.Empty);
        }

        // COMPREHENSIVE VALIDATION METHODS (keep existing for internal validation)
        public async Task<(bool IsValid, string ErrorMessage)> ValidateCreateRequestAsync(CertificationCreateDto dto)
        {
            _logger.LogDebug("Performing comprehensive validation for certification creation request");

            // User existence validation
            var userValidation = await ValidateUserExistsAsync(dto.UserId);
            if (!userValidation.IsValid)
                return userValidation;

            // Title validation
            var titleValidation = ValidateCertificationTitle(dto.CertificationTitle);
            if (!titleValidation.IsValid)
                return titleValidation;

            // File validation
            var fileValidation = ValidateFile(dto.File);
            if (!fileValidation.IsValid)
                return fileValidation;

            // Business rules validation
            var businessRulesValidation = await ValidateBusinessRulesForCreateAsync(dto.UserId, dto.CourseType, dto.CertificationTitle, dto.File.Length);
            if (!businessRulesValidation.IsValid)
                return businessRulesValidation;

            _logger.LogDebug("Comprehensive validation successful for certification creation request");
            return (true, string.Empty);
        }

        public async Task<(bool IsValid, string ErrorMessage)> ValidateUpdateRequestAsync(int id, CertificationUpdateDto dto, Guid userId)
        {
            _logger.LogDebug("Performing comprehensive validation for certification update request for ID {CertificationId}", id);

            // Title validation
            var titleValidation = ValidateCertificationTitle(dto.CertificationTitle);
            if (!titleValidation.IsValid)
                return titleValidation;

            // File validation (if new file provided)
            if (dto.NewFile is { Length: > 0 })
            {
                var fileValidation = ValidateFile(dto.NewFile);
                if (!fileValidation.IsValid)
                    return fileValidation;
            }

            // Business rules validation
            var businessRulesValidation = await ValidateBusinessRulesForUpdateAsync(id, userId, dto.CourseType, dto.CertificationTitle, dto.NewFile?.Length);
            if (!businessRulesValidation.IsValid)
                return businessRulesValidation;

            _logger.LogDebug("Comprehensive validation successful for certification update request for ID {CertificationId}", id);
            return (true, string.Empty);
        }

        // UTILITY METHODS
        public (string physical, string? contentType) GetPhysicalPath(Certification certification)
        {
            var root = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var physical = Path.Combine(root, certification.FilePath.TrimStart('/', '\\').Replace("/", Path.DirectorySeparatorChar.ToString()));
            return (physical, certification.ContentType);
        }

        // LEGACY METHODS (for backward compatibility)
        [Obsolete("Use CreateCertificationAsync instead")]
        public async Task<Certification> AddAsync(Certification cert)
        {
            _logger.LogWarning("Using obsolete method AddAsync for certification creation");

            cert.UploadedAtUtc = DateTime.UtcNow;
            await _context.Certifications.AddAsync(cert);
            await _context.SaveChangesAsync();
            return cert;
        }

        [Obsolete("Use UpdateCertificationAsync instead")]
        public async Task<Certification?> UpdateAsync(Certification cert)
        {
            _logger.LogWarning("Using obsolete method UpdateAsync for certification update");

            var existing = await _context.Certifications.FindAsync(cert.Id);
            if (existing == null) return null;
            _context.Entry(existing).CurrentValues.SetValues(cert);
            await _context.SaveChangesAsync();
            return existing;
        }

        // HELPER METHODS
        private async Task<string> SaveFileAsync(IFormFile file)
        {
            _logger.LogDebug("Saving file: {FileName}, Size: {FileSize}", file.FileName, file.Length);

            var root = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var folder = Path.Combine("uploads", "certifications", DateTime.UtcNow.Year.ToString(), DateTime.UtcNow.Month.ToString("00"));
            var fullFolder = Path.Combine(root, folder);
            Directory.CreateDirectory(fullFolder);
            var safeName = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName)}";
            var fullPath = Path.Combine(fullFolder, safeName);
            await using var fs = System.IO.File.Create(fullPath);
            await file.CopyToAsync(fs);

            var relativePath = "/" + Path.Combine(folder, safeName).Replace("\\", "/");
            _logger.LogInformation("File saved successfully to: {FilePath}", relativePath);

            return relativePath;
        }

        private static bool IsValidFileSignature(IFormFile file)
        {
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            
            try
            {
                using var reader = new BinaryReader(file.OpenReadStream());
                var headerBytes = reader.ReadBytes(8);
                file.OpenReadStream().Position = 0; // Reset position
                
                return extension switch
                {
                    ".pdf" => headerBytes.Take(4).SequenceEqual(new byte[] { 0x25, 0x50, 0x44, 0x46 }), // %PDF
                    ".jpg" or ".jpeg" => headerBytes.Take(3).SequenceEqual(new byte[] { 0xFF, 0xD8, 0xFF }), // JPEG
                    ".png" => headerBytes.Take(8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }), // PNG
                    _ => false
                };
            }
            catch
            {
                return false;
            }
            finally
            {
                if (file.OpenReadStream().CanSeek)
                    file.OpenReadStream().Seek(0, SeekOrigin.Begin);
            }
        }

        private static bool AreTitlesSimilar(string title1, string title2)
        {
            if (string.IsNullOrWhiteSpace(title1) || string.IsNullOrWhiteSpace(title2))
                return false;

            // Normalize titles for comparison
            var normalized1 = title1.Trim().ToLowerInvariant()
                .Replace("certification", "cert")
                .Replace("certificate", "cert")
                .Replace("  ", " ");
            
            var normalized2 = title2.Trim().ToLowerInvariant()
                .Replace("certification", "cert")
                .Replace("certificate", "cert")
                .Replace("  ", " ");

            // Check for exact match after normalization
            if (normalized1 == normalized2)
                return true;

            // Check if one title contains the other
            if (normalized1.Length >= 5 && normalized2.Length >= 5)
            {
                if (normalized1.Contains(normalized2) || normalized2.Contains(normalized1))
                    return true;
            }

            // Calculate simple similarity (common words)
            var words1 = normalized1.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
            var words2 = normalized2.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
            
            if (words1.Count == 0 || words2.Count == 0)
                return false;

            var commonWords = words1.Intersect(words2).Count();
            var totalWords = Math.Max(words1.Count, words2.Count);
            var similarity = (double)commonWords / totalWords;

            return similarity >= 0.7;
        }
    }
}