using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using HRMS.Services.Interfaces.GenericClient;
using HRMS.Services.Common.Constant;
using HRMS.Services.Common.Behaviors;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.IO;

namespace HRMS.Services.Repositories
{
    public class WorkDetailRepository : IWorkDetailRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<WorkDetailRepository> _logger;
        
        public WorkDetailRepository(
            ApplicationDbContext context, 
            IWebHostEnvironment env, 
            IGenericUserClientRepository userClient,
            ILogger<WorkDetailRepository> logger)
        {
            _context = context;
            _env = env;
            _userClient = userClient ?? throw new ArgumentNullException(nameof(userClient));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        // File validation constants
        private static readonly Dictionary<string, string[]> AllowedFileTypes = new()
        {
            { ".pdf", new[] { "application/pdf" } },
            { ".doc", new[] { "application/msword" } },
            { ".docx", new[] { "application/vnd.openxmlformats-officedocument.wordprocessingml.document" } },
            { ".jpg", new[] { "image/jpeg", "image/jpg" } },
            { ".jpeg", new[] { "image/jpeg", "image/jpg" } },
            { ".png", new[] { "image/png" } }
        };

        // Business rules constants
        // Removed MaxFilesPerUser limit to allow unlimited work entries
        private const long MaxTotalStoragePerUser = 50_000_000; // 50MB
        private const long MaxCreateFileSize = 10_000_000; // 10MB
        private const long MaxUpdateFileSize = 15_000_000; // 15MB
        private const int MaxFilesPerCompany = 3;

        // RESULT WRAPPER METHODS

        public async Task<Result<IEnumerable<WorkDetail>>> GetAllAsync()
        {
            _logger.LogInformation("Retrieving all work details");

            try
            {
                var workDetails = await _context.WorkDetails.AsNoTracking()
                    .OrderByDescending(w => w.UploadedAtUtc).ToListAsync();

                _logger.LogInformation("Work details retrieved successfully. Count: {Count}", workDetails.Count);

                return new Result<IEnumerable<WorkDetail>>
                {
                    Success = true,
                    Data = workDetails,
                    Message = "Work details retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving work details");
                return new Result<IEnumerable<WorkDetail>>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving work details: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<IEnumerable<WorkDetail>>> GetByUserAsync(Guid userId)
        {
            _logger.LogInformation("Retrieving work details by UserId. UserId: {UserId}", userId);

            try
            {
                // Validate user exists
                _logger.LogDebug("Validating user existence. UserId: {UserId}", userId);
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.IsValid)
                {
                    _logger.LogWarning("User validation failed. UserId: {UserId}, Error: {Error}", userId, userValidation.ErrorMessage);
                    return new Result<IEnumerable<WorkDetail>>
                    {
                        Success = false,
                        Data = null,
                        Message = userValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                var workDetails = await _context.WorkDetails.AsNoTracking()
                    .Where(w => w.UserId == userId)
                    .OrderByDescending(w => w.UploadedAtUtc).ToListAsync();

                _logger.LogInformation("User work details retrieved successfully. UserId: {UserId}, Count: {Count}", userId, workDetails.Count);

                return new Result<IEnumerable<WorkDetail>>
                {
                    Success = true,
                    Data = workDetails,
                    Message = "User work details retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user work details. UserId: {UserId}", userId);
                return new Result<IEnumerable<WorkDetail>>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving user work details: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<WorkDetail?>> GetByIdAsync(int id)
        {
            _logger.LogInformation("Retrieving work detail by ID. WorkDetailId: {WorkDetailId}", id);

            try
            {
                var workDetail = await _context.WorkDetails.FirstOrDefaultAsync(w => w.Id == id);

                if (workDetail == null)
                {
                    _logger.LogWarning("Work detail not found. WorkDetailId: {WorkDetailId}", id);
                    return new Result<WorkDetail?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Work detail not found",
                        StatusCode = "404"
                    };
                }

                _logger.LogInformation("Work detail retrieved successfully. WorkDetailId: {WorkDetailId}, UserId: {UserId}, CompanyName: {CompanyName}", 
                    id, workDetail.UserId, workDetail.CompanyName);

                return new Result<WorkDetail?>
                {
                    Success = true,
                    Data = workDetail,
                    Message = "Work detail retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving work detail. WorkDetailId: {WorkDetailId}", id);
                return new Result<WorkDetail?>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving work detail: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<bool>> DeleteAsync(int id)
        {
            _logger.LogInformation("Deleting work detail. WorkDetailId: {WorkDetailId}", id);

            try
            {
                var existing = await _context.WorkDetails.FindAsync(id);
                if (existing == null)
                {
                    _logger.LogWarning("Work detail not found for deletion. WorkDetailId: {WorkDetailId}", id);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Work detail not found",
                        StatusCode = "404"
                    };
                }

                _logger.LogDebug("Removing work detail from database. WorkDetailId: {WorkDetailId}, UserId: {UserId}, CompanyName: {CompanyName}", 
                    id, existing.UserId, existing.CompanyName);

                _context.WorkDetails.Remove(existing);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Work detail deleted successfully. WorkDetailId: {WorkDetailId}, UserId: {UserId}", 
                    id, existing.UserId);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Work detail deleted successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting work detail. WorkDetailId: {WorkDetailId}", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Error deleting work detail: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<WorkDetail?>> VerifyAsync(int id, Guid userId, Guid adminId, string? verifierName)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting work detail verification. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, UserId: {UserId}, AdminId: {AdminId}, VerifierName: {VerifierName}", 
                operationId, id, userId, adminId, verifierName);

            try
            {
                // Validate admin user
                _logger.LogDebug("Validating admin user. OperationId: {OperationId}, AdminId: {AdminId}", operationId, adminId);
                var adminValidation = await ValidateAdminUserAsync(adminId);
                if (!adminValidation.IsValid)
                {
                    _logger.LogWarning("Admin validation failed. OperationId: {OperationId}, AdminId: {AdminId}, Error: {Error}", 
                        operationId, adminId, adminValidation.ErrorMessage);
                    return new Result<WorkDetail?>
                    {
                        Success = false,
                        Data = null,
                        Message = adminValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                // Validate regular user
                _logger.LogDebug("Validating regular user. OperationId: {OperationId}, UserId: {UserId}", operationId, userId);
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.IsValid)
                {
                    _logger.LogWarning("User validation failed. OperationId: {OperationId}, UserId: {UserId}, Error: {Error}", 
                        operationId, userId, userValidation.ErrorMessage);
                    return new Result<WorkDetail?>
                    {
                        Success = false,
                        Data = null,
                        Message = userValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                var entity = await _context.WorkDetails.FindAsync(id);
                if (entity == null)
                {
                    _logger.LogWarning("Work detail not found for verification. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}", 
                        operationId, id);
                    return new Result<WorkDetail?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Work detail not found",
                        StatusCode = "404"
                    };
                }

                if (entity.UserId != userId)
                {
                    _logger.LogWarning("UserId mismatch in verification. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, ExpectedUserId: {ExpectedUserId}, ActualUserId: {ActualUserId}", 
                        operationId, id, userId, entity.UserId);
                    return new Result<WorkDetail?>
                    {
                        Success = false,
                        Data = null,
                        Message = "UserId mismatch. Cannot verify this work detail.",
                        StatusCode = "400"
                    };
                }

                _logger.LogDebug("Updating verification status. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}", operationId, id);

                entity.IsVerified = true;
                entity.VerifiedAtUtc = DateTime.UtcNow;
                entity.VerifiedByAdminId = adminId;
                entity.VerifiedBy = string.IsNullOrWhiteSpace(verifierName) ? adminId.ToString() : verifierName;

                await _context.SaveChangesAsync();

                _logger.LogInformation("Work detail verified successfully. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, UserId: {UserId}, AdminId: {AdminId}", 
                    operationId, id, userId, adminId);

                return new Result<WorkDetail?>
                {
                    Success = true,
                    Data = entity,
                    Message = "Work detail verified successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying work detail. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, UserId: {UserId}, AdminId: {AdminId}", 
                    operationId, id, userId, adminId);
                return new Result<WorkDetail?>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error verifying work detail: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<WorkDetail>> CreateWorkDetailWithValidationAsync(Guid userId, string companyName, string description, WorkDocumentType documentType, IFormFile file)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting work detail creation. OperationId: {OperationId}, UserId: {UserId}, CompanyName: {CompanyName}, DocumentType: {DocumentType}, FileName: {FileName}, FileSize: {FileSize}", 
                operationId, userId, companyName, documentType, file?.FileName, file?.Length);

            try
            {
                // Comprehensive validation including user existence
                _logger.LogDebug("Starting comprehensive validation. OperationId: {OperationId}", operationId);
                var validation = await ValidateCreateRequestAsync(userId, companyName, file, documentType, description);
                if (!validation.IsValid)
                {
                    _logger.LogWarning("Create validation failed. OperationId: {OperationId}, UserId: {UserId}, Error: {Error}", 
                        operationId, userId, validation.ErrorMessage);
                    return new Result<WorkDetail>
                    {
                        Success = false,
                        Data = null,
                        Message = validation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                // Create work detail
                _logger.LogDebug("Creating work detail entity. OperationId: {OperationId}", operationId);
                var result = await CreateWorkDetailAsync(userId, companyName, description, documentType, file);

                _logger.LogInformation("Work detail created successfully. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, UserId: {UserId}, CompanyName: {CompanyName}", 
                    operationId, result.Id, userId, companyName);

                return new Result<WorkDetail>
                {
                    Success = true,
                    Data = result,
                    Message = "Work detail created successfully",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating work detail. OperationId: {OperationId}, UserId: {UserId}, CompanyName: {CompanyName}", 
                    operationId, userId, companyName);
                return new Result<WorkDetail>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error creating work detail: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<WorkDetail?>> UpdateWorkDetailAsync(int id, string companyName, string description, WorkDocumentType documentType, IFormFile? newFile = null)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting work detail update. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, CompanyName: {CompanyName}, DocumentType: {DocumentType}, HasNewFile: {HasNewFile}", 
                operationId, id, companyName, documentType, newFile != null);

            try
            {
                // Validate update request
                _logger.LogDebug("Validating update request. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}", operationId, id);
                var validation = await ValidateUpdateRequestAsync(id, companyName, newFile);
                if (!validation.IsValid)
                {
                    _logger.LogWarning("Update validation failed. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, Error: {Error}", 
                        operationId, id, validation.ErrorMessage);
                    return new Result<WorkDetail?>
                    {
                        Success = false,
                        Data = null,
                        Message = validation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                var entity = await _context.WorkDetails.FindAsync(id);
                if (entity == null)
                {
                    _logger.LogWarning("Work detail not found for update. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}", 
                        operationId, id);
                    return new Result<WorkDetail?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Work detail not found",
                        StatusCode = "404"
                    };
                }

                _logger.LogDebug("Updating work detail properties. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, OldCompanyName: {OldCompanyName}, NewCompanyName: {NewCompanyName}", 
                    operationId, id, entity.CompanyName, companyName);

                // Update basic properties
                entity.CompanyName = companyName;
                entity.Description = description;
                entity.DocumentType = documentType;

                // Handle file replacement if provided
                if (newFile is { Length: > 0 })
                {
                    _logger.LogDebug("Replacing file. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, OldFileName: {OldFileName}, NewFileName: {NewFileName}, NewFileSize: {NewFileSize}", 
                        operationId, id, entity.OriginalFileName, newFile.FileName, newFile.Length);

                    // Delete old file
                    var (oldPhysical, _) = GetPhysicalPath(entity);
                    if (System.IO.File.Exists(oldPhysical))
                    {
                        _logger.LogDebug("Deleting old physical file. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, OldFilePath: {OldFilePath}", 
                            operationId, id, oldPhysical);
                        System.IO.File.Delete(oldPhysical);
                    }

                    // Save new file
                    var newFilePath = await SaveFileAsync(newFile);
                    entity.FilePath = newFilePath;
                    entity.OriginalFileName = newFile.FileName;
                    entity.ContentType = newFile.ContentType;
                    entity.FileSizeBytes = newFile.Length;

                    _logger.LogDebug("New file saved successfully. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, NewFilePath: {NewFilePath}", 
                        operationId, id, newFilePath);
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation("Work detail updated successfully. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, UserId: {UserId}, CompanyName: {CompanyName}", 
                    operationId, id, entity.UserId, companyName);

                return new Result<WorkDetail?>
                {
                    Success = true,
                    Data = entity,
                    Message = "Work detail updated successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating work detail. OperationId: {OperationId}, WorkDetailId: {WorkDetailId}, CompanyName: {CompanyName}", 
                    operationId, id, companyName);
                return new Result<WorkDetail?>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error updating work detail: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<bool>> DeleteWithFileAsync(int id)
        {
            _logger.LogInformation("Starting work detail deletion with file. WorkDetailId: {WorkDetailId}", id);

            try
            {
                var entity = await _context.WorkDetails.FindAsync(id);
                if (entity == null)
                {
                    _logger.LogWarning("Work detail not found for deletion with file. WorkDetailId: {WorkDetailId}", id);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Work detail not found",
                        StatusCode = "404"
                    };
                }

                var fileSizeBytes = entity.FileSizeBytes;
                var userId = entity.UserId;
                var companyName = entity.CompanyName;

                // Delete physical file
                var (physical, _) = GetPhysicalPath(entity);
                if (System.IO.File.Exists(physical))
                {
                    _logger.LogDebug("Deleting physical file. WorkDetailId: {WorkDetailId}, FilePath: {FilePath}, FileSize: {FileSize}", 
                        id, physical, fileSizeBytes);
                    System.IO.File.Delete(physical);
                }
                else
                {
                    _logger.LogWarning("Physical file not found for deletion. WorkDetailId: {WorkDetailId}, FilePath: {FilePath}", 
                        id, physical);
                }

                // Delete database record
                _context.WorkDetails.Remove(entity);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Work detail and file deleted successfully. WorkDetailId: {WorkDetailId}, UserId: {UserId}, CompanyName: {CompanyName}, FileSizeBytes: {FileSizeBytes}", 
                    id, userId, companyName, fileSizeBytes);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Work detail and associated file deleted successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting work detail with file. WorkDetailId: {WorkDetailId}", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Error deleting work detail with file: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<object>> GetUserStatsAsync(Guid userId)
        {
            _logger.LogInformation("Retrieving user statistics. UserId: {UserId}", userId);

            try
            {
                // Validate user exists
                _logger.LogDebug("Validating user for stats. UserId: {UserId}", userId);
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.IsValid)
                {
                    _logger.LogWarning("User validation failed for stats. UserId: {UserId}, Error: {Error}", userId, userValidation.ErrorMessage);
                    return new Result<object>
                    {
                        Success = false,
                        Data = null,
                        Message = userValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                var fileCount = await GetUserFileCountAsync(userId);
                var totalStorage = await GetUserTotalStorageBytesAsync(userId);
                
                var stats = new
                {
                    FileCount = fileCount,
                    MaxFiles = (int?)null, // No limit on number of files
                    TotalStorageBytes = totalStorage,
                    MaxStorageBytes = MaxTotalStoragePerUser,
                    TotalStorageMB = Math.Round(totalStorage / 1024.0 / 1024.0, 2),
                    MaxStorageMB = MaxTotalStoragePerUser / 1024 / 1024,
                    RemainingFiles = (int?)null, // No limit on remaining files
                    RemainingStorageBytes = Math.Max(0, MaxTotalStoragePerUser - totalStorage)
                };

                _logger.LogInformation("User statistics retrieved successfully. UserId: {UserId}, FileCount: {FileCount}, TotalStorageMB: {TotalStorageMB}", 
                    userId, fileCount, stats.TotalStorageMB);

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
                _logger.LogError(ex, "Error retrieving user statistics. UserId: {UserId}", userId);
                return new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving user statistics: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<(string physical, string? contentType)>> GetFileForViewAsync(int id)
        {
            _logger.LogInformation("Retrieving file for view. WorkDetailId: {WorkDetailId}", id);

            try
            {
                var entity = await _context.WorkDetails.FirstOrDefaultAsync(w => w.Id == id);
                if (entity == null)
                {
                    _logger.LogWarning("Work detail not found for file view. WorkDetailId: {WorkDetailId}", id);
                    return new Result<(string physical, string? contentType)>
                    {
                        Success = false,
                        Data = (string.Empty, null),
                        Message = "Work detail not found",
                        StatusCode = "404"
                    };
                }
                
                var (physical, contentType) = GetPhysicalPath(entity);
                if (!System.IO.File.Exists(physical))
                {
                    _logger.LogWarning("Physical file not found for view. WorkDetailId: {WorkDetailId}, FilePath: {FilePath}", id, physical);
                    return new Result<(string physical, string? contentType)>
                    {
                        Success = false,
                        Data = (string.Empty, null),
                        Message = "File not found on disk",
                        StatusCode = "404"
                    };
                }

                _logger.LogInformation("File retrieved for view successfully. WorkDetailId: {WorkDetailId}, UserId: {UserId}, FilePath: {FilePath}", 
                    id, entity.UserId, physical);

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
                _logger.LogError(ex, "Error retrieving file for view. WorkDetailId: {WorkDetailId}", id);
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
            _logger.LogInformation("Retrieving file for download. WorkDetailId: {WorkDetailId}", id);

            try
            {
                var entity = await _context.WorkDetails.FirstOrDefaultAsync(w => w.Id == id);
                if (entity == null)
                {
                    _logger.LogWarning("Work detail not found for file download. WorkDetailId: {WorkDetailId}", id);
                    return new Result<(byte[] content, string? contentType, string fileName)?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Work detail not found",
                        StatusCode = "404"
                    };
                }
                
                var (physical, contentType) = GetPhysicalPath(entity);
                if (!System.IO.File.Exists(physical))
                {
                    _logger.LogWarning("Physical file not found for download. WorkDetailId: {WorkDetailId}, FilePath: {FilePath}", id, physical);
                    return new Result<(byte[] content, string? contentType, string fileName)?>
                    {
                        Success = false,
                        Data = null,
                        Message = "File not found on disk",
                        StatusCode = "404"
                    };
                }
                
                _logger.LogDebug("Reading file content for download. WorkDetailId: {WorkDetailId}, FileSize: {FileSize}", 
                    id, entity.FileSizeBytes);

                var bytes = await System.IO.File.ReadAllBytesAsync(physical);
                var fileData = (bytes, contentType, entity.OriginalFileName);

                _logger.LogInformation("File retrieved for download successfully. WorkDetailId: {WorkDetailId}, UserId: {UserId}, FileName: {FileName}, BytesRead: {BytesRead}", 
                    id, entity.UserId, entity.OriginalFileName, bytes.Length);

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
                _logger.LogError(ex, "Error retrieving file for download. WorkDetailId: {WorkDetailId}", id);
                return new Result<(byte[] content, string? contentType, string fileName)?>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving file for download: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<int>> CleanupUserFilesAsync(Guid userId)
        {
            _logger.LogInformation("Starting user files cleanup. UserId: {UserId}", userId);

            try
            {
                // Validate user exists
                _logger.LogDebug("Validating user for cleanup. UserId: {UserId}", userId);
                var userValidation = await ValidateUserExistsAsync(userId);
                if (!userValidation.IsValid)
                {
                    _logger.LogWarning("User validation failed for cleanup. UserId: {UserId}, Error: {Error}", userId, userValidation.ErrorMessage);
                    return new Result<int>
                    {
                        Success = false,
                        Data = 0,
                        Message = userValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                var userFiles = await _context.WorkDetails
                    .Where(w => w.UserId == userId)
                    .OrderByDescending(w => w.UploadedAtUtc)
                    .ToListAsync();

                var oldestFiles = userFiles
                    .OrderBy(f => f.UploadedAtUtc)
                    .Take(userFiles.Count - 3) // Keep only 3 newest files
                    .ToList();

                _logger.LogDebug("Files to cleanup identified. UserId: {UserId}, TotalFiles: {TotalFiles}, FilesToCleanup: {FilesToCleanup}", 
                    userId, userFiles.Count, oldestFiles.Count);

                var totalFreedStorage = 0L;
                foreach (var file in oldestFiles)
                {
                    var (physical, _) = GetPhysicalPath(file);
                    if (System.IO.File.Exists(physical)) 
                    {
                        _logger.LogDebug("Deleting old file. UserId: {UserId}, WorkDetailId: {WorkDetailId}, FilePath: {FilePath}, FileSize: {FileSize}", 
                            userId, file.Id, physical, file.FileSizeBytes);
                        System.IO.File.Delete(physical);
                        totalFreedStorage += file.FileSizeBytes;
                    }
                    
                    _context.WorkDetails.Remove(file);
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation("User files cleanup completed. UserId: {UserId}, CleanedCount: {CleanedCount}, FreedStorageBytes: {FreedStorageBytes}, FreedStorageMB: {FreedStorageMB}", 
                    userId, oldestFiles.Count, totalFreedStorage, Math.Round(totalFreedStorage / 1024.0 / 1024.0, 2));

                return new Result<int>
                {
                    Success = true,
                    Data = oldestFiles.Count,
                    Message = $"Cleaned up {oldestFiles.Count} old files for user",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cleaning up user files. UserId: {UserId}", userId);
                return new Result<int>
                {
                    Success = false,
                    Data = 0,
                    Message = $"Error cleaning up user files: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        // UTILITY METHODS (these can remain as simple returns since they're used internally)

        public async Task<int> GetUserFileCountAsync(Guid userId)
        {
            _logger.LogDebug("Getting user file count. UserId: {UserId}", userId);
            try
            {
                var count = await _context.WorkDetails
                    .Where(w => w.UserId == userId)
                    .CountAsync();
                _logger.LogDebug("User file count retrieved. UserId: {UserId}, Count: {Count}", userId, count);
                return count;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user file count. UserId: {UserId}", userId);
                throw;
            }
        }

        public async Task<long> GetUserTotalStorageBytesAsync(Guid userId)
        {
            _logger.LogDebug("Getting user total storage. UserId: {UserId}", userId);
            try
            {
                var totalBytes = await _context.WorkDetails
                    .Where(w => w.UserId == userId)
                    .SumAsync(w => w.FileSizeBytes);
                _logger.LogDebug("User total storage retrieved. UserId: {UserId}, TotalBytes: {TotalBytes}, TotalMB: {TotalMB}", 
                    userId, totalBytes, Math.Round(totalBytes / 1024.0 / 1024.0, 2));
                return totalBytes;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user total storage. UserId: {UserId}", userId);
                throw;
            }
        }

        public async Task<int> GetUserCompanyFileCountAsync(Guid userId, string companyName)
        {
            _logger.LogDebug("Getting user company file count. UserId: {UserId}, CompanyName: {CompanyName}", userId, companyName);
            try
            {
                var count = await _context.WorkDetails
                    .Where(w => w.UserId == userId && 
                               w.CompanyName.ToLower() == companyName.ToLower())
                    .CountAsync();
                _logger.LogDebug("User company file count retrieved. UserId: {UserId}, CompanyName: {CompanyName}, Count: {Count}", 
                    userId, companyName, count);
                return count;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user company file count. UserId: {UserId}, CompanyName: {CompanyName}", userId, companyName);
                throw;
            }
        }

        public async Task<IEnumerable<WorkDetail>> GetUserFilesByCompanyAsync(Guid userId, string companyName)
        {
            _logger.LogDebug("Getting user files by company. UserId: {UserId}, CompanyName: {CompanyName}", userId, companyName);
            try
            {
                var files = await _context.WorkDetails
                    .Where(w => w.UserId == userId && 
                               w.CompanyName.ToLower() == companyName.ToLower())
                    .AsNoTracking()
                    .ToListAsync();
                _logger.LogDebug("User files by company retrieved. UserId: {UserId}, CompanyName: {CompanyName}, Count: {Count}", 
                    userId, companyName, files.Count);
                return files;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user files by company. UserId: {UserId}, CompanyName: {CompanyName}", userId, companyName);
                throw;
            }
        }

        // VALIDATION METHODS (keep existing)
        public async Task<(bool IsValid, string ErrorMessage)> ValidateUserExistsAsync(Guid userId)
        {
            _logger.LogDebug("Validating user existence. UserId: {UserId}", userId);
            
            if (userId == Guid.Empty)
            {
                _logger.LogDebug("Invalid userId format (empty GUID). UserId: {UserId}", userId);
                return (false, "Invalid userId format.");
            }

            try
            {
                var result = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{userId}");
                if (!result.Success || !result.Data)
                {
                    _logger.LogDebug("User does not exist. UserId: {UserId}", userId);
                    return (false, "Invalid userId. The specified user does not exist.");
                }
                _logger.LogDebug("User validation successful. UserId: {UserId}", userId);
                return (true, string.Empty);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating user existence. UserId: {UserId}", userId);
                return (false, $"Error validating user: {ex.Message}");
            }
        }

        public async Task<(bool IsValid, string ErrorMessage)> ValidateAdminUserAsync(Guid adminId)
        {
            _logger.LogDebug("Validating admin user. AdminId: {AdminId}", adminId);
            
            if (adminId == Guid.Empty)
            {
                _logger.LogDebug("Invalid adminId format (empty GUID). AdminId: {AdminId}", adminId);
                return (false, "Invalid adminId format.");
            }

            try
            {
                var result = await _userClient.GetAsync<Result<dynamic>>($"{ApiConstants.GetUserDetails}/{adminId}");
                if (!result.Success || result.Data == null)
                {
                    _logger.LogDebug("Admin user does not exist. AdminId: {AdminId}", adminId);
                    return (false, "Invalid adminId. The specified admin does not exist.");
                }

                // Check for required role (assuming the result has roles)
                var userData = result.Data;
                if (userData.Roles != null)
                {
                    var roles = ((IEnumerable<dynamic>)userData.Roles).Select(r => r.ToString()).ToList();
                    if (!roles.Any(r => string.Equals(r, "hrms_admin", StringComparison.OrdinalIgnoreCase)))
                    {
                        _logger.LogDebug("Admin user lacks required role. AdminId: {AdminId}, Roles: {Roles}", adminId, string.Join(",", roles));
                        return (false, "The specified adminId does not have the required HRMS_ADMIN role.");
                    }
                }

                _logger.LogDebug("Admin validation successful. AdminId: {AdminId}", adminId);
                return (true, string.Empty);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating admin user. AdminId: {AdminId}", adminId);
                return (false, $"Error validating admin user: {ex.Message}");
            }
        }

        public async Task<(bool IsValid, string ErrorMessage)> ValidateCreateRequestAsync(Guid userId, string companyName, IFormFile file, WorkDocumentType documentType, string description)
        {
            _logger.LogDebug("Starting create request validation. UserId: {UserId}, CompanyName: {CompanyName}, DocumentType: {DocumentType}, FileName: {FileName}, FileSize: {FileSize}", 
                userId, companyName, documentType, file?.FileName, file?.Length);

            // User existence validation
            var userValidation = await ValidateUserExistsAsync(userId);
            if (!userValidation.IsValid)
                return userValidation;

            // Required fields validation
            if (string.IsNullOrWhiteSpace(companyName))
            {
                _logger.LogDebug("Company name validation failed - empty or null");
                return (false, "Company name is required.");
            }

            if (file == null || file.Length == 0)
            {
                _logger.LogDebug("File validation failed - null or empty");
                return (false, "File is required.");
            }

            // File type validation
            if (!IsValidFileType(file))
            {
                _logger.LogDebug("File type validation failed. FileName: {FileName}, ContentType: {ContentType}", file.FileName, file.ContentType);
                return (false, "Invalid file type. Only PDF, DOC, DOCX, JPG, and PNG files are allowed.");
            }

            // File size validation for create
            var maxSizeMB = MaxCreateFileSize / 1024 / 1024;
            if (file.Length > MaxCreateFileSize)
            {
                _logger.LogDebug("File size validation failed. FileSize: {FileSize}, MaxSize: {MaxSize}", file.Length, MaxCreateFileSize);
                return (false, $"File size cannot exceed {maxSizeMB}MB.");
            }

            // Description length validation
            if (!string.IsNullOrEmpty(description) && description.Length > 1000)
                return (false, "Description cannot exceed 1000 characters.");

            // Business rules validation
            var userFiles = await _context.WorkDetails
                .Where(w => w.UserId == userId)
                .AsNoTracking()
                .ToListAsync();

            _logger.LogDebug("Retrieved user files for validation. UserId: {UserId}, FileCount: {FileCount}", userId, userFiles.Count);

            // REMOVED: Total files per user limit validation
            // Users can now add unlimited work entries

            // Total storage size per user limit
            var totalUserStorageBytes = userFiles.Sum(f => f.FileSizeBytes);
            if (totalUserStorageBytes + file.Length > MaxTotalStoragePerUser)
            {
                var maxStorageMB = MaxTotalStoragePerUser / 1024 / 1024;
                _logger.LogDebug("Total storage limit would be exceeded. UserId: {UserId}, CurrentStorage: {CurrentStorage}, NewFileSize: {NewFileSize}, MaxStorage: {MaxStorage}", 
                    userId, totalUserStorageBytes, file.Length, MaxTotalStoragePerUser);
                return (false, $"Total storage limit ({maxStorageMB}MB) exceeded for this user.");
            }

            // Files per company limit
            var companyFiles = userFiles.Where(f => 
                f.CompanyName.Equals(companyName, StringComparison.OrdinalIgnoreCase));
            if (companyFiles.Count() >= MaxFilesPerCompany)
            {
                _logger.LogDebug("Maximum files per company limit exceeded. UserId: {UserId}, CompanyName: {CompanyName}, CurrentCount: {CurrentCount}, MaxAllowed: {MaxAllowed}", 
                    userId, companyName, companyFiles.Count(), MaxFilesPerCompany);
                return (false, $"Maximum {MaxFilesPerCompany} files allowed per company.");
            }

            // Check for duplicates
            if (userFiles.Any(w =>
                w.CompanyName.Equals(companyName, StringComparison.OrdinalIgnoreCase) &&
                w.DocumentType == documentType &&
                (w.Description ?? "").Equals(description ?? "", StringComparison.OrdinalIgnoreCase)))
            {
                _logger.LogDebug("Duplicate work detail detected. UserId: {UserId}, CompanyName: {CompanyName}, DocumentType: {DocumentType}, Description: {Description}", 
                    userId, companyName, documentType, description);
                return (false, "Duplicate work detail record for this user.");
            }

            _logger.LogDebug("Create request validation passed. UserId: {UserId}, CompanyName: {CompanyName}", userId, companyName);
            return (true, string.Empty);
        }

        public async Task<(bool IsValid, string ErrorMessage)> ValidateUpdateRequestAsync(int id, string companyName, IFormFile? newFile = null)
        {
            _logger.LogDebug("Starting update request validation. WorkDetailId: {WorkDetailId}, CompanyName: {CompanyName}, HasNewFile: {HasNewFile}", 
                id, companyName, newFile != null);

            // Check if work detail exists and get user ID for validation
            var workDetail = await _context.WorkDetails.FirstOrDefaultAsync(w => w.Id == id);
            if (workDetail == null)
            {
                _logger.LogDebug("Work detail not found for update validation. WorkDetailId: {WorkDetailId}", id);
                return (false, "Work detail not found.");
            }

            // User existence validation
            var userValidation = await ValidateUserExistsAsync(workDetail.UserId);
            if (!userValidation.IsValid)
            {
                _logger.LogDebug("Associated user validation failed. WorkDetailId: {WorkDetailId}, UserId: {UserId}", id, workDetail.UserId);
                return (false, "Associated user no longer exists.");
            }

            if (string.IsNullOrWhiteSpace(companyName))
            {
                _logger.LogDebug("Company name validation failed in update - empty or null");
                return (false, "Company name is required.");
            }

            if (newFile is { Length: > 0 })
            {
                // File type validation
                if (!IsValidFileType(newFile))
                {
                    _logger.LogDebug("New file type validation failed. FileName: {FileName}, ContentType: {ContentType}", 
                        newFile.FileName, newFile.ContentType);
                    return (false, "Invalid file type. Only PDF, DOC, DOCX, JPG, and PNG files are allowed.");
                }

                // File size validation for update
                var maxSizeMB = MaxUpdateFileSize / 1024 / 1024;
                if (newFile.Length > MaxUpdateFileSize)
                {
                    _logger.LogDebug("New file size validation failed. FileSize: {FileSize}, MaxSize: {MaxSize}", 
                        newFile.Length, MaxUpdateFileSize);
                    return (false, $"File size cannot exceed {maxSizeMB}MB.");
                }
            }

            _logger.LogDebug("Update request validation passed. WorkDetailId: {WorkDetailId}, CompanyName: {CompanyName}", id, companyName);
            return (true, string.Empty);
        }

        public (bool IsValid, string ErrorMessage) ValidateUpdateRequest(string companyName, IFormFile? newFile = null)
        {
            if (string.IsNullOrWhiteSpace(companyName))
                return (false, "Company name is required.");

            if (newFile is { Length: > 0 })
            {
                // File type validation
                if (!IsValidFileType(newFile))
                    return (false, "Invalid file type. Only PDF, DOC, DOCX, JPG, and PNG files are allowed.");

                // File size validation for update
                var maxSizeMB = MaxUpdateFileSize / 1024 / 1024;
                if (newFile.Length > maxSizeMB * 1024 * 1024)
                    return (false, $"File size cannot exceed {maxSizeMB}MB.");
            }

            return (true, string.Empty);
        }

        public async Task<(bool IsValid, string ErrorMessage, List<Guid> InvalidUserIds)> ValidateUsersExistAsync(IEnumerable<Guid> userIds)
        {
            _logger.LogDebug("Starting bulk user validation. UserCount: {UserCount}", userIds.Count());
            
            var invalidUsers = new List<Guid>();
            var validationTasks = userIds.Select(async userId =>
            {
                var validation = await ValidateUserExistsAsync(userId);
                if (!validation.IsValid)
                    invalidUsers.Add(userId);
                return validation;
            });

            await Task.WhenAll(validationTasks);

            if (invalidUsers.Any())
            {
                _logger.LogDebug("Bulk user validation failed. InvalidUserCount: {InvalidUserCount}, InvalidUsers: {InvalidUsers}", 
                    invalidUsers.Count, string.Join(",", invalidUsers));
                return (false, $"The following users do not exist: {string.Join(", ", invalidUsers)}", invalidUsers);
            }

            _logger.LogDebug("Bulk user validation passed. UserCount: {UserCount}", userIds.Count());
            return (true, string.Empty, new List<Guid>());
        }

        public async Task<(object? Stats, string ErrorMessage)> GetUserStatsWithValidationAsync(Guid userId)
        {
            var userValidation = await ValidateUserExistsAsync(userId);
            if (!userValidation.IsValid)
                return (null, userValidation.ErrorMessage);

            var fileCount = await GetUserFileCountAsync(userId);
            var totalStorage = await GetUserTotalStorageBytesAsync(userId);
            
            var stats = new
            {
                FileCount = fileCount,
                MaxFiles = (int?)null, // No limit on number of files
                TotalStorageBytes = totalStorage,
                MaxStorageBytes = MaxTotalStoragePerUser,
                TotalStorageMB = Math.Round(totalStorage / 1024.0 / 1024.0, 2),
                MaxStorageMB = MaxTotalStoragePerUser / 1024 / 1024,
                RemainingFiles = (int?)null, // No limit on remaining files
                RemainingStorageBytes = Math.Max(0, MaxTotalStoragePerUser - totalStorage)
            };

            return (stats, string.Empty);
        }

        public async Task<(WorkDetail? Result, string ErrorMessage)> VerifyWorkDetailAsync(int id, Guid userId, Guid adminId, string? verifierName = null)
        {
            _logger.LogDebug("Starting work detail verification (tuple method). WorkDetailId: {WorkDetailId}, UserId: {UserId}, AdminId: {AdminId}", 
                id, userId, adminId);

            // Validate admin user
            var adminValidation = await ValidateAdminUserAsync(adminId);
            if (!adminValidation.IsValid)
                return (null, adminValidation.ErrorMessage);

            // Validate regular user
            var userValidation = await ValidateUserExistsAsync(userId);
            if (!userValidation.IsValid)
                return (null, userValidation.ErrorMessage);

            var entity = await _context.WorkDetails.FindAsync(id);
            if (entity == null)
                return (null, "Work detail not found.");

            if (entity.UserId != userId)
                return (null, "UserId mismatch. Cannot verify this work detail.");

            entity.IsVerified = true;
            entity.VerifiedAtUtc = DateTime.UtcNow;
            entity.VerifiedByAdminId = adminId;
            entity.VerifiedBy = string.IsNullOrWhiteSpace(verifierName) ? adminId.ToString() : verifierName;

            await _context.SaveChangesAsync();
            return (entity, string.Empty);
        }

        // LEGACY/BACKWARD COMPATIBILITY METHODS
        public async Task<WorkDetail> CreateWorkDetailAsync(Guid userId, string companyName, string description, WorkDocumentType documentType, IFormFile file)
        {
            _logger.LogDebug("Creating work detail (legacy method). UserId: {UserId}, CompanyName: {CompanyName}, DocumentType: {DocumentType}, FileName: {FileName}", 
                userId, companyName, documentType, file.FileName);

            // Save file
            var filePath = await SaveFileAsync(file);

            // Create entity
            var entity = new WorkDetail
            {
                UserId = userId,
                CompanyName = companyName,
                Description = description,
                DocumentType = documentType,
                FilePath = filePath,
                OriginalFileName = file.FileName,
                ContentType = file.ContentType,
                FileSizeBytes = file.Length,
                UploadedAtUtc = DateTime.UtcNow
            };

            await _context.WorkDetails.AddAsync(entity);
            await _context.SaveChangesAsync();

            _logger.LogDebug("Work detail created (legacy method). WorkDetailId: {WorkDetailId}, UserId: {UserId}, FilePath: {FilePath}", 
                entity.Id, userId, filePath);

            return entity;
        }

        public (string physical, string? contentType) GetPhysicalPath(WorkDetail workDetail)
        {
            var root = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var physical = Path.Combine(root, workDetail.FilePath.TrimStart('/', '\\').Replace("/", Path.DirectorySeparatorChar.ToString()));
            return (physical, workDetail.ContentType);
        }

        private async Task<string> SaveFileAsync(IFormFile file)
        {
            _logger.LogDebug("Saving file. FileName: {FileName}, FileSize: {FileSize}", file.FileName, file.Length);

            var root = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var folder = Path.Combine("uploads", "workdetails", DateTime.UtcNow.Year.ToString(), DateTime.UtcNow.Month.ToString("00"));
            var fullFolder = Path.Combine(root, folder);
            Directory.CreateDirectory(fullFolder);
            var safeName = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName)}";
            var fullPath = Path.Combine(fullFolder, safeName);
            
            await using var fs = System.IO.File.Create(fullPath);
            await file.CopyToAsync(fs);
            
            var relativePath = "/" + Path.Combine(folder, safeName).Replace("\\", "/");
            
            _logger.LogDebug("File saved successfully. OriginalFileName: {OriginalFileName}, SavedPath: {SavedPath}, SafeName: {SafeName}", 
                file.FileName, relativePath, safeName);

            return relativePath;
        }

        // LEGACY METHODS (keep for backward compatibility but mark as obsolete)
        [Obsolete("Use CreateWorkDetailWithValidationAsync instead")]
        public async Task<WorkDetail> AddAsync(WorkDetail detail)
        {
            _logger.LogWarning("Using obsolete AddAsync method. Consider using CreateWorkDetailWithValidationAsync instead. UserId: {UserId}", detail.UserId);
            
            detail.UploadedAtUtc = DateTime.UtcNow;
            await _context.WorkDetails.AddAsync(detail);
            await _context.SaveChangesAsync();
            return detail;
        }

        [Obsolete("Use UpdateWorkDetailAsync instead")]
        public async Task<WorkDetail?> UpdateAsync(WorkDetail detail)
        {
            _logger.LogWarning("Using obsolete UpdateAsync method. Consider using UpdateWorkDetailAsync instead. WorkDetailId: {WorkDetailId}", detail.Id);
            
            var existing = await _context.WorkDetails.FindAsync(detail.Id);
            if (existing == null) return null;
            _context.Entry(existing).CurrentValues.SetValues(detail);
            await _context.SaveChangesAsync();
            return existing;
        }

        private static bool IsValidFileType(IFormFile file)
        {
            if (file == null || string.IsNullOrEmpty(file.FileName))
                return false;

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            var contentType = file.ContentType?.ToLowerInvariant();

            // Check extension and MIME type
            if (!AllowedFileTypes.ContainsKey(extension))
                return false;

            var validContentTypes = AllowedFileTypes[extension];
            if (!validContentTypes.Contains(contentType))
                return false;

            // Additional file signature validation for security
            try
            {
                return IsValidFileSignature(file, extension);
            }
            catch
            {
                return false;
            }
        }

        private static bool IsValidFileSignature(IFormFile file, string extension)
        {
            try
            {
                using var reader = new BinaryReader(file.OpenReadStream());
                var headerBytes = reader.ReadBytes(8);

                var isValid = extension switch
                {
                    ".pdf" => headerBytes.Take(4).SequenceEqual(new byte[] { 0x25, 0x50, 0x44, 0x46 }), // %PDF
                    ".jpg" or ".jpeg" => headerBytes.Take(3).SequenceEqual(new byte[] { 0xFF, 0xD8, 0xFF }), // JPEG
                    ".png" => headerBytes.Take(8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }), // PNG
                    ".doc" => headerBytes.Take(8).SequenceEqual(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }), // DOC
                    ".docx" => headerBytes.Take(4).SequenceEqual(new byte[] { 0x50, 0x4B, 0x03, 0x04 }) || // ZIP signature (DOCX is ZIP-based)
                               headerBytes.Take(4).SequenceEqual(new byte[] { 0x50, 0x4B, 0x07, 0x08 }),
                    _ => false
                };

                return isValid;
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
    }
}