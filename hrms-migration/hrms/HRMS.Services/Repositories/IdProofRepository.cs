using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using iText.Commons.Actions.Contexts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace HRMS.Services.Repositories
{
    public class IdProofRepository : IIdProofRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<IdProofRepository> _logger;

        public IdProofRepository(ApplicationDbContext context, ILogger<IdProofRepository> logger)
        {
            _context = context;
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        // ============================================================
        // Single, canonical labels (EDIT THESE if you want ALL CAPS)
        // ============================================================
        private static readonly string[] AllowedLabels =
        {
            "Aadhaar",
            "Pan Card",
            "Passport",
            "Driving License",
            "Voter Id"
        };

        private static readonly HashSet<string> AllowedLabelsSetCI =
            new HashSet<string>(AllowedLabels, StringComparer.OrdinalIgnoreCase);

        // Map label -> validation pattern/messages (switching on label)
        private static (bool ok, string err) ValidateNumberByLabel(string label, string cleanNumber)
        {
            return label switch
            {
                "Aadhaar" => (Regex.IsMatch(cleanNumber, @"^\d{12}$"), "Aadhaar number must be 12 digits."),
                "Pan Card" => (Regex.IsMatch(cleanNumber, @"^[A-Z]{5}\d{4}[A-Z]$"), "PAN must be in the format ABCDE1234F."),
                "Passport" => (Regex.IsMatch(cleanNumber, @"^[A-Z]\d{7}$"), "Passport number must start with a letter followed by 7 digits."),
                "Driving License" => (Regex.IsMatch(cleanNumber, @"^[A-Z0-9]{8,20}$"), "Driving License number is invalid."),
                "Voter Id" => (Regex.IsMatch(cleanNumber, @"^[A-Z]{3}\d{7}$"), "Voter ID must be in the format ABC1234567."),
                _ => (false, "Invalid document type.")
            };
        }

        // ============================================================
        // Canonicalizer: take any input, return EXACT canonical label
        // Only the five labels above are accepted; else return empty.
        // ============================================================
        private static string CanonicalizeLabel(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            var trimmed = input.Trim();

            // Strict: only accept if it's one of the allowed labels (case-insensitive)
            if (!AllowedLabelsSetCI.Contains(trimmed)) return string.Empty;

            // Return the exact casing/spacing as defined in AllowedLabels
            return AllowedLabels.First(l => l.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
        }

        // Legacy cleanup for reads: whatever is in DB, force to our canonical label if possible
        private static string ToCanonicalForRead(string? stored)
        {
            if (string.IsNullOrWhiteSpace(stored)) return string.Empty;

            // 1) Direct (case-insensitive) match to our canonical labels
            var direct = CanonicalizeLabel(stored);
            if (!string.IsNullOrEmpty(direct)) return direct;

            // 2) Best-effort normalization from legacy data (hyphens/underscores/spaces)
            var s = stored.Trim();
            var compact = Regex.Replace(s, @"[\s_]+", " ").Trim();

            var try1 = CanonicalizeLabel(compact);
            if (!string.IsNullOrEmpty(try1)) return try1;

            // Sometimes hyphenated/underscored historical values
            compact = compact.Replace("-", " ");
            var try2 = CanonicalizeLabel(compact);
            if (!string.IsNullOrEmpty(try2)) return try2;

            // Could attempt mapping of a few very common legacy variants here if needed,
            // but per your request, we aim for ONE format only.

            // 3) If we cannot map, just return the stored value (so you notice and can fix data)
            return stored;
        }

        // Create response copy with canonical label
        private static IdProof ShapeForResponse(IdProof entity)
        {
            if (entity == null) return entity!;
            return new IdProof
            {
                Id = entity.Id,
                UserId = entity.UserId,
                DocumentType = ToCanonicalForRead(entity.DocumentType), // ALWAYS the single label
                DocumentNumber = entity.DocumentNumber,
                UseAsPhotoId = entity.UseAsPhotoId,
                UseAsDateOfBirthProof = entity.UseAsDateOfBirthProof,
                UseAsCurrentAddressProof = entity.UseAsCurrentAddressProof,
                UseAsPermanentAddressProof = entity.UseAsPermanentAddressProof,
                UploadedAtUtc = entity.UploadedAtUtc,
                IsVerified = entity.IsVerified,
                VerifiedAtUtc = entity.VerifiedAtUtc,
                VerifiedByAdminId = entity.VerifiedByAdminId,
                VerifiedBy = entity.VerifiedBy,
                FilePath = entity.FilePath
            };
        }

        private static IEnumerable<IdProof> ShapeListForResponse(IEnumerable<IdProof> items)
            => items.Select(ShapeForResponse).ToList();

        private static readonly string[] AllowedFileTypes =
        {
            "image/jpeg", "image/jpg", "image/png", "application/pdf"
        };

        private static readonly string[] AllowedExtensions =
        {
            ".jpg", ".jpeg", ".png", ".pdf"
        };

        // =========================
        // Queries
        // =========================

        public async Task<Result<IEnumerable<IdProof>>> GetAllAsync()
        {
            try
            {
                var idProofs = await _context.IdProofs
                    .AsNoTracking()
                    .OrderByDescending(p => p.UploadedAtUtc)
                    .ToListAsync();

                return new Result<IEnumerable<IdProof>>
                {
                    Success = true,
                    Data = ShapeListForResponse(idProofs),
                    Message = "ID proofs retrieved successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving ID proofs");
                return new Result<IEnumerable<IdProof>>
                {
                    Success = false,
                    Message = "Failed to retrieve ID proofs",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<IdProof>> GetByIdAsync(int id)
        {
            try
            {
                var idProof = await _context.IdProofs.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
                if (idProof == null)
                {
                    return new Result<IdProof>
                    {
                        Success = false,
                        Message = "ID proof not found",
                        Errors = new List<Errors> { new() { ErrorMessage = "ID proof not found", ErrorCode = 404 } }
                    };
                }

                return new Result<IdProof>
                {
                    Success = true,
                    Data = ShapeForResponse(idProof),
                    Message = "ID proof retrieved successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving ID proof by ID");
                return new Result<IdProof>
                {
                    Success = false,
                    Message = "Failed to retrieve ID proof",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<IEnumerable<IdProof>>> GetByUserAsync(Guid userId)
        {
            try
            {
                var idProofs = await _context.IdProofs.AsNoTracking()
                    .Where(p => p.UserId == userId)
                    .OrderByDescending(p => p.UploadedAtUtc)
                    .ToListAsync();

                return new Result<IEnumerable<IdProof>>
                {
                    Success = true,
                    Data = ShapeListForResponse(idProofs),
                    Message = "User ID proofs retrieved successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user ID proofs");
                return new Result<IEnumerable<IdProof>>
                {
                    Success = false,
                    Message = "Failed to retrieve user ID proofs",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // =========================
        // Mutations
        // =========================

        public async Task<Result<IdProof>> AddAsync(IdProof proof)
        {
            try
            {
                var label = CanonicalizeLabel(proof.DocumentType);
                if (string.IsNullOrEmpty(label))
                {
                    var allowed = string.Join(", ", AllowedLabels);
                    return new Result<IdProof>
                    {
                        Success = false,
                        Message = $"Invalid document type. Allowed values: {allowed}.",
                        Errors = new List<Errors> { new() { ErrorMessage = "Invalid document type.", ErrorCode = 400 } }
                    };
                }

                // Persist EXACT canonical label
                proof.DocumentType = label;
                proof.DocumentNumber = (proof.DocumentNumber ?? string.Empty).Trim().ToUpperInvariant();
                proof.UploadedAtUtc = DateTime.UtcNow;

                await _context.IdProofs.AddAsync(proof);
                await _context.SaveChangesAsync();

                return new Result<IdProof>
                {
                    Success = true,
                    Data = ShapeForResponse(proof), // returns the same canonical label
                    Message = "ID proof created successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding ID proof");
                return new Result<IdProof>
                {
                    Success = false,
                    Message = "Failed to create ID proof",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }


        // using Microsoft.EntityFrameworkCore;

        public async Task<Result<IdProof>> UpdateAsync(IdProof proof)
        {
            try
            {
                var existing = await _context.IdProofs.FindAsync(proof.Id);
                if (existing == null)
                {
                    return new Result<IdProof>
                    {
                        Success = false,
                        Message = "ID proof not found",
                        Errors = new() { new() { ErrorMessage = "ID proof not found", ErrorCode = 404 } }
                    };
                }

                // Canonicalize document type
                var label = CanonicalizeLabel(proof.DocumentType);
                if (string.IsNullOrEmpty(label))
                {
                    var allowed = string.Join(", ", AllowedLabels);
                    return new Result<IdProof>
                    {
                        Success = false,
                        Message = $"Invalid document type. Allowed values: {allowed}.",
                        Errors = new() { new() { ErrorMessage = "Invalid document type.", ErrorCode = 400 } }
                    };
                }

                // --- Always update non-file fields ---
                existing.DocumentType = label;
                existing.DocumentNumber = (proof.DocumentNumber ?? string.Empty).Trim().ToUpperInvariant();
                existing.UseAsPhotoId = proof.UseAsPhotoId;
                existing.UseAsDateOfBirthProof = proof.UseAsDateOfBirthProof;
                existing.UseAsCurrentAddressProof = proof.UseAsCurrentAddressProof;
                existing.UseAsPermanentAddressProof = proof.UseAsPermanentAddressProof;

                // --- Update file fields ONLY if a new file (or any file metadata) is provided ---
                var replacingFile =
                    !string.IsNullOrWhiteSpace(proof.FilePath) ||
                    !string.IsNullOrWhiteSpace(proof.OriginalFileName) ||
                    !string.IsNullOrWhiteSpace(proof.ContentType) ||
                    proof.FileSizeBytes > 0;

                if (replacingFile)
                {
                    existing.FilePath = string.IsNullOrWhiteSpace(proof.FilePath) ? existing.FilePath : proof.FilePath;
                    existing.OriginalFileName = string.IsNullOrWhiteSpace(proof.OriginalFileName) ? existing.OriginalFileName : proof.OriginalFileName;
                    existing.ContentType = string.IsNullOrWhiteSpace(proof.ContentType) ? existing.ContentType : proof.ContentType;
                    if (proof.FileSizeBytes > 0) existing.FileSizeBytes = proof.FileSizeBytes;
                }
                // NOTE: No else-branch that blocks updates. We simply leave file columns as-is.

                // Let EF detect changes naturally (tracked entity); no manual IsModified toggling
                var affected = await _context.SaveChangesAsync();

                return new Result<IdProof>
                {
                    Success = true,
                    Data = ShapeForResponse(existing),
                    Message = affected > 0 ? "ID proof updated successfully" : "No changes detected."
                };
            }
            catch (DbUpdateException ex)
            {
                var root = ex.GetBaseException()?.Message ?? ex.Message;
                _logger.LogError(ex, "DB error updating ID proof: {Root}", root);
                return new Result<IdProof>
                {
                    Success = false,
                    Message = "Failed to update ID proof",
                    Errors = new() { new() { ErrorMessage = root, ErrorCode = 500 } }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating ID proof");
                return new Result<IdProof>
                {
                    Success = false,
                    Message = "Failed to update ID proof",
                    Errors = new() { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }




        public async Task<Result<bool>> DeleteAsync(int id)
        {
            try
            {
                var entity = await _context.IdProofs.FindAsync(id);
                if (entity == null)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "ID proof not found",
                        Errors = new List<Errors> { new() { ErrorMessage = "ID proof not found", ErrorCode = 404 } }
                    };
                }

                _context.IdProofs.Remove(entity);
                await _context.SaveChangesAsync();

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "ID proof deleted successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting ID proof");
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to delete ID proof",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<IdProof>> VerifyAsync(int id, Guid userId, Guid adminId, string? verifierName)
        {
            try
            {
                var entity = await _context.IdProofs.FindAsync(id);
                if (entity == null)
                {
                    return new Result<IdProof>
                    {
                        Success = false,
                        Message = "ID proof not found",
                        Errors = new List<Errors> { new() { ErrorMessage = "ID proof not found", ErrorCode = 404 } }
                    };
                }

                if (entity.UserId != userId)
                {
                    return new Result<IdProof>
                    {
                        Success = false,
                        Message = "User ID mismatch",
                        Errors = new List<Errors> { new() { ErrorMessage = "User ID mismatch", ErrorCode = 400 } }
                    };
                }

                entity.IsVerified = true;
                entity.VerifiedAtUtc = DateTime.UtcNow;
                entity.VerifiedByAdminId = adminId;
                entity.VerifiedBy = !string.IsNullOrWhiteSpace(verifierName) ? verifierName : adminId.ToString();

                await _context.SaveChangesAsync();

                return new Result<IdProof>
                {
                    Success = true,
                    Data = ShapeForResponse(entity),
                    Message = "ID proof verified successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying ID proof");
                return new Result<IdProof>
                {
                    Success = false,
                    Message = "Failed to verify ID proof",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<int>> GetUserIdProofCountAsync(Guid userId)
        {
            try
            {
                var count = await _context.IdProofs
                    .Where(p => p.UserId == userId)
                    .CountAsync();

                return new Result<int>
                {
                    Success = true,
                    Data = count,
                    Message = "User ID proof count retrieved successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user ID proof count");
                return new Result<int>
                {
                    Success = false,
                    Message = "Failed to get user ID proof count",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<IdProof>> GetByUserAndDocumentTypeAsync(Guid userId, string documentType)
        {
            try
            {
                // Canonicalize the incoming type to enforce single format when filtering as well
                var label = CanonicalizeLabel(documentType);
                if (string.IsNullOrEmpty(label))
                {
                    return new Result<IdProof>
                    {
                        Success = true,
                        Data = null,
                        Message = "No ID proof found for the specified document type"
                    };
                }

                var entity = await _context.IdProofs
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.UserId == userId &&
                                              p.DocumentType.Equals(label, StringComparison.OrdinalIgnoreCase));

                return new Result<IdProof>
                {
                    Success = true,
                    Data = entity != null ? ShapeForResponse(entity) : null,
                    Message = entity != null ? "ID proof found" : "No ID proof found for the specified document type"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving ID proof by user and document type");
                return new Result<IdProof>
                {
                    Success = false,
                    Message = "Failed to retrieve ID proof by document type",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<bool>> DocumentNumberExistsAsync(string documentNumber, int? excludeId = null)
        {
            try
            {
                var exists = await _context.IdProofs
                    .AsNoTracking()
                    .AnyAsync(p => p.DocumentNumber == documentNumber && (!excludeId.HasValue || p.Id != excludeId.Value));

                return new Result<bool>
                {
                    Success = true,
                    Data = exists,
                    Message = "Document number existence check completed"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking document number existence");
                return new Result<bool>
                {
                    Success = false,
                    Message = "Failed to check document number existence",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // Add this new method for global document number validation
        public async Task<Result<bool>> DocumentNumberExistsGloballyAsync(string documentNumber, int? excludeId = null)
        {
            try
            {
                var cleanNumber = (documentNumber ?? string.Empty).Trim().ToUpperInvariant();
                var exists = await _context.IdProofs
                    .AsNoTracking()
                    .AnyAsync(p => p.DocumentNumber == cleanNumber && (!excludeId.HasValue || p.Id != excludeId.Value));

                return new Result<bool>
                {
                    Success = true,
                    Data = exists,
                    Message = "Global document number existence check completed"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking global document number existence");
                return new Result<bool>
                {
                    Success = false,
                    Message = "Failed to check global document number existence",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // Add this new method for global image validation
        public async Task<Result<bool>> ValidateImageDuplicationGloballyAsync(IFormFile file, int? excludeId = null)
        {
            try
            {
                if (file == null || file.Length == 0)
                {
                    return new Result<bool>
                    {
                        Success = true,
                        Data = true,
                        Message = "No file to validate"
                    };
                }

                // Calculate file hash for comparison
                string fileHash = await CalculateFileHashAsync(file);
                
                // Get all existing files globally (not just for current user)
                var existingProofs = await _context.IdProofs
                    .AsNoTracking()
                    .Where(p => !excludeId.HasValue || p.Id != excludeId.Value)
                    .ToListAsync();

                // Check if any existing file has the same hash
                foreach (var proof in existingProofs)
                {
                    if (!string.IsNullOrEmpty(proof.FilePath) && File.Exists(proof.FilePath))
                    {
                        string existingFileHash = await CalculateFileHashFromPathAsync(proof.FilePath);
                        if (fileHash.Equals(existingFileHash, StringComparison.OrdinalIgnoreCase))
                        {
                            return new Result<bool>
                            {
                                Success = false,
                                Data = false,
                                Message = $"This image file is already used by another user for document type '{proof.DocumentType}'. Each document must have a unique image file across all users.",
                                Errors = new List<Errors> 
                                { 
                                    new() 
                                    { 
                                        ErrorMessage = "Duplicate image file detected globally", 
                                        ErrorCode = 400 
                                    } 
                                }
                            };
                        }
                    }
                }

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Image file is unique globally"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating global image duplication");
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to validate global image duplication",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // Update the ValidateCreateBusinessRulesAsync method
        public async Task<Result<bool>> ValidateCreateBusinessRulesAsync(Guid userId, string documentType, string documentNumber, IFormFile file = null)
        {
            try
            {
                var existing = await _context.IdProofs.AsNoTracking()
                    .Where(p => p.UserId == userId)
                    .ToListAsync();

                var label = CanonicalizeLabel(documentType);
                if (string.IsNullOrEmpty(label))
                {
                    var allowed = string.Join(", ", AllowedLabels);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"Invalid document type. Allowed values: {allowed}.",
                        Errors = new List<Errors> { new() { ErrorMessage = "Invalid document type.", ErrorCode = 400 } }
                    };
                }

                // Check for same document type
                var sameExists = existing.Any(p =>
                    p.DocumentType.Equals(label, StringComparison.OrdinalIgnoreCase));
                if (sameExists)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"You already have an ID proof for '{label}'. Only one ID proof per type is allowed.",
                        Errors = new List<Errors> { new() { ErrorMessage = $"Duplicate document type '{label}'", ErrorCode = 400 } }
                    };
                }

                // Check maximum limit
                if (existing.Count >= 5)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Maximum limit of 5 ID proofs reached. You cannot upload more ID proofs.",
                        Errors = new List<Errors> { new() { ErrorMessage = "Maximum limit reached", ErrorCode = 400 } }
                    };
                }

                // Check for duplicate document number GLOBALLY
                var numUpper = (documentNumber ?? string.Empty).Trim().ToUpperInvariant();
                var globalDocNumCheck = await DocumentNumberExistsGloballyAsync(numUpper);
                if (!globalDocNumCheck.Success)
                {
                    return globalDocNumCheck;
                }
                if (globalDocNumCheck.Data)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "This document number already exists in the system. Document numbers must be unique across all users.",
                        Errors = new List<Errors> { new() { ErrorMessage = "Duplicate document number globally", ErrorCode = 400 } }
                    };
                }

                // Validate image duplication if file is provided
                if (file != null)
                {
                    // First check within the same user (prevents same user from using same image for different docs)
                    var userImageValidation = await ValidateImageDuplicationAsync(file, userId);
                    if (!userImageValidation.Success)
                    {
                        return userImageValidation;
                    }

                    // Then check globally (prevents different users from using same image)
                    var globalImageValidation = await ValidateImageDuplicationGloballyAsync(file);
                    if (!globalImageValidation.Success)
                    {
                        return globalImageValidation;
                    }
                }

                return new Result<bool> { Success = true, Data = true, Message = "Business rules validation passed" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating create rules");
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to validate business rules",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // Update the ValidateUpdateBusinessRulesAsync method
        public async Task<Result<bool>> ValidateUpdateBusinessRulesAsync(int id, Guid userId, string documentType, string documentNumber, IFormFile file = null)
        {
            try
            {
                var existing = await _context.IdProofs.AsNoTracking()
                    .Where(p => p.UserId == userId)
                    .ToListAsync();

                var label = CanonicalizeLabel(documentType);
                if (string.IsNullOrEmpty(label))
                {
                    var allowed = string.Join(", ", AllowedLabels);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"Invalid document type. Allowed values: {allowed}.",
                        Errors = new List<Errors> { new() { ErrorMessage = "Invalid document type.", ErrorCode = 400 } }
                    };
                }

                // Check for document type conflict (excluding current record)
                var conflict = existing.FirstOrDefault(p =>
                    p.Id != id && p.DocumentType.Equals(label, StringComparison.OrdinalIgnoreCase));
                if (conflict != null)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = $"You already have another ID proof for '{label}'. Only one ID proof per type is allowed.",
                        Errors = new List<Errors> { new() { ErrorMessage = $"Duplicate document type '{label}'", ErrorCode = 400 } }
                    };
                }

                // Check for duplicate document number GLOBALLY (excluding current record)
                var numUpper = (documentNumber ?? string.Empty).Trim().ToUpperInvariant();
                var globalDocNumCheck = await DocumentNumberExistsGloballyAsync(numUpper, id);
                if (!globalDocNumCheck.Success)
                {
                    return globalDocNumCheck;
                }
                if (globalDocNumCheck.Data)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "This document number already exists in the system. Document numbers must be unique across all users.",
                        Errors = new List<Errors> { new() { ErrorMessage = "Duplicate document number globally", ErrorCode = 400 } }
                    };
                }

                // Validate image duplication if file is provided (excluding current record)
                if (file != null)
                {
                    // First check within the same user (prevents same user from using same image for different docs)
                    var userImageValidation = await ValidateImageDuplicationAsync(file, userId, id);
                    if (!userImageValidation.Success)
                    {
                        return userImageValidation;
                    }

                    // Then check globally (prevents different users from using same image)
                    var globalImageValidation = await ValidateImageDuplicationGloballyAsync(file, id);
                    if (!globalImageValidation.Success)
                    {
                        return globalImageValidation;
                    }
                }

                return new Result<bool> { Success = true, Data = true, Message = "Update business rules validation passed" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating update rules");
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to validate business rules",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public Result<string> GetNormalizedDocumentType(string documentType)
        {
            try
            {
                var label = CanonicalizeLabel(documentType);
                return new Result<string>
                {
                    Success = !string.IsNullOrEmpty(label),
                    Data = label,
                    Message = !string.IsNullOrEmpty(label) ? "Document type normalized successfully" : "Invalid document type"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error normalizing document type");
                return new Result<string>
                {
                    Success = false,
                    Message = "Failed to normalize document type",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<object>> GetAvailableDocumentTypesAsync(Guid userId)
        {
            try
            {
                var existing = await _context.IdProofs.AsNoTracking()
                    .Where(p => p.UserId == userId)
                    .ToListAsync();

                var used = existing
                    .Select(p => ToCanonicalForRead(p.DocumentType))
                    .Where(l => AllowedLabelsSetCI.Contains(l))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var available = AllowedLabels
                    .Where(l => !used.Contains(l))
                    .Select(l => new { label = l })
                    .ToList();

                var result = new
                {
                    availableTypes = available,
                    usedTypes = used.Select(l => new { label = l }).ToList(),
                    maxAllowed = 5,
                    currentCount = existing.Count,
                    canAddMore = existing.Count < 5 && available.Any()
                };

                return new Result<object>
                {
                    Success = true,
                    Data = result,
                    Message = "Available document types retrieved successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting available document types");
                return new Result<object>
                {
                    Success = false,
                    Message = "Failed to get available document types",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        public async Task<Result<object>> GetUserStatsAsync(Guid userId)
        {
            try
            {
                var existing = await _context.IdProofs.AsNoTracking()
                    .Where(p => p.UserId == userId)
                    .OrderByDescending(p => p.UploadedAtUtc)
                    .ToListAsync();

                var result = new
                {
                    totalIdProofs = existing.Count,
                    maxAllowed = 5,
                    remainingSlots = Math.Max(0, 5 - existing.Count),
                    documentTypes = existing.Select(p =>
                    {
                        var label = ToCanonicalForRead(p.DocumentType);
                        return new
                        {
                            label,
                            documentNumber = p.DocumentNumber,
                            isVerified = p.IsVerified,
                            uploadedAt = p.UploadedAtUtc
                        };
                    }).ToList()
                };

                return new Result<object>
                {
                    Success = true,
                    Data = result,
                    Message = "User stats retrieved successfully"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user stats");
                return new Result<object>
                {
                    Success = false,
                    Message = "Failed to get user stats",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // =========================
        // Utilities
        // =========================
        private static bool IsValidFileSignature(IFormFile file, string extension)
        {
            try
            {
                using var reader = new BinaryReader(file.OpenReadStream());
                var signatures = new Dictionary<string, List<byte[]>>
                {
                    { ".jpg",  new List<byte[]> { new byte[] { 0xFF, 0xD8, 0xFF } } },
                    { ".jpeg", new List<byte[]> { new byte[] { 0xFF, 0xD8, 0xFF } } },
                    { ".png",  new List<byte[]> { new byte[] { 0x89, 0x50, 0x4E, 0x47 } } },
                    { ".pdf",  new List<byte[]> { new byte[] { 0x25, 0x50, 0x44, 0x46 } } }
                };

                if (signatures.TryGetValue(extension, out var validSignatures))
                {
                    var headerBytes = reader.ReadBytes(8);
                    return validSignatures.Any(signature =>
                        headerBytes.Length >= signature.Length &&
                        headerBytes.Take(signature.Length).SequenceEqual(signature));
                }

                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                try
                {
                    var stream = file.OpenReadStream();
                    if (stream.CanSeek) stream.Seek(0, SeekOrigin.Begin);
                }
                catch { /* ignore */ }
            }
        }

        // Add this method to your IdProofRepository class
        public async Task<Result<bool>> ValidateImageDuplicationAsync(IFormFile file, Guid userId, int? excludeId = null)
        {
            try
            {
                if (file == null || file.Length == 0)
                {
                    return new Result<bool>
                    {
                        Success = true,
                        Data = true,
                        Message = "No file to validate"
                    };
                }

                // Calculate file hash for comparison
                string fileHash = await CalculateFileHashAsync(file);
                
                // Get existing files for the user
                var existingProofs = await _context.IdProofs
                    .AsNoTracking()
                    .Where(p => p.UserId == userId && (!excludeId.HasValue || p.Id != excludeId.Value))
                    .ToListAsync();

                // Check if any existing file has the same hash
                foreach (var proof in existingProofs)
                {
                    if (!string.IsNullOrEmpty(proof.FilePath) && File.Exists(proof.FilePath))
                    {
                        string existingFileHash = await CalculateFileHashFromPathAsync(proof.FilePath);
                        if (fileHash.Equals(existingFileHash, StringComparison.OrdinalIgnoreCase))
                        {
                            return new Result<bool>
                            {
                                Success = false,
                                Data = false,
                                Message = $"This image file is already used for another document ({proof.DocumentType}). Each document must have a unique image file.",
                                Errors = new List<Errors> 
                                { 
                                    new() 
                                    { 
                                        ErrorMessage = "Duplicate image file detected", 
                                        ErrorCode = 400 
                                    } 
                                }
                            };
                        }
                    }
                }

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Image file is unique"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating image duplication");
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to validate image duplication",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message, ErrorCode = 500 } }
                };
            }
        }

        // Helper method to calculate file hash
        private async Task<string> CalculateFileHashAsync(IFormFile file)
        {
            using var stream = file.OpenReadStream();
            using var sha256 = System.Security.Cryptography.SHA256.Create();
    
            var hashBytes = await Task.Run(() => sha256.ComputeHash(stream));
            return Convert.ToBase64String(hashBytes);
        }

        // Helper method to calculate hash from file path
        private async Task<string> CalculateFileHashFromPathAsync(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            using var sha256 = System.Security.Cryptography.SHA256.Create();
    
            var hashBytes = await Task.Run(() => sha256.ComputeHash(stream));
            return Convert.ToBase64String(hashBytes);
        }

        // =========================
        // Business Logic & Validation
        // =========================

        public Result<bool> ValidateDocumentType(string documentType)
        {
            if (string.IsNullOrWhiteSpace(documentType))
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Document type is required.",
                    Errors = new List<Errors> { new() { ErrorMessage = "Document type is required.", ErrorCode = 400 } }
                };
            }

            var label = CanonicalizeLabel(documentType);
            if (string.IsNullOrEmpty(label))
            {
                var allowed = string.Join(", ", AllowedLabels);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Invalid document type. Allowed values: {allowed}.",
                    Errors = new List<Errors> { new() { ErrorMessage = $"Invalid document type. Allowed values: {allowed}.", ErrorCode = 400 } }
                };
            }

            return new Result<bool> { Success = true, Data = true, Message = "Document type is valid" };
        }

        public Result<bool> ValidateDocumentNumber(string documentType, string documentNumber)
        {
            if (string.IsNullOrWhiteSpace(documentNumber))
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Document number is required.",
                    Errors = new List<Errors> { new() { ErrorMessage = "Document number is required.", ErrorCode = 400 } }
                };
            }

            var label = CanonicalizeLabel(documentType);
            if (string.IsNullOrEmpty(label))
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Invalid document type.",
                    Errors = new List<Errors> { new() { ErrorMessage = "Invalid document type.", ErrorCode = 400 } }
                };
            }

            var clean = documentNumber.Trim().Replace(" ", "").ToUpperInvariant();
            var (ok, msg) = ValidateNumberByLabel(label, clean);

            return new Result<bool>
            {
                Success = ok,
                Data = ok,
                Message = ok ? "Document number is valid" : msg,
                Errors = ok ? null : new List<Errors> { new() { ErrorMessage = msg, ErrorCode = 400 } }
            };
        }

        public Result<bool> ValidateFile(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "File is required.",
                    Errors = new List<Errors> { new() { ErrorMessage = "File is required.", ErrorCode = 400 } }
                };
            }

            if (file.Length > 5 * 1024 * 1024)
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "File size cannot exceed 5MB.",
                    Errors = new List<Errors> { new() { ErrorMessage = "File size cannot exceed 5MB.", ErrorCode = 400 } }
                };
            }

            if (!AllowedFileTypes.Contains((file.ContentType ?? string.Empty).ToLowerInvariant()))
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Invalid file type. Allowed types: JPG, JPEG, PNG, PDF",
                    Errors = new List<Errors> { new() { ErrorMessage = "Invalid file type. Allowed types: JPG, JPEG, PNG, PDF", ErrorCode = 400 } }
                };
            }

            var extension = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
            if (!AllowedExtensions.Contains(extension))
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Invalid file extension. Allowed extensions: .jpg, .jpeg, .png, .pdf",
                    Errors = new List<Errors> { new() { ErrorMessage = "Invalid file extension. Allowed extensions: .jpg, .jpeg, .png, .pdf", ErrorCode = 400 } }
                };
            }

            if (!IsValidFileSignature(file, extension))
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "File appears to be corrupted or has an invalid format.",
                    Errors = new List<Errors> { new() { ErrorMessage = "File appears to be corrupted or has an invalid format.", ErrorCode = 400 } }
                };
            }

            return new Result<bool> { Success = true, Data = true, Message = "File is valid" };
        }
    }
}
