using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using HRMS.Services.Common.Constant;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class IdProofsController : ControllerBase
    {
        private readonly IIdProofRepository _repository;
        private readonly IWebHostEnvironment _env;
        private readonly IGenericUserClientRepository _userClient;

        public IdProofsController(
            IIdProofRepository repository,
            IWebHostEnvironment env,
            IGenericUserClientRepository userClient)
        {
            _repository = repository;
            _env = env;
            _userClient = userClient ?? throw new ArgumentNullException(nameof(userClient));
        }

        private static IdProofDto ToDto(IdProof p) => new()
        {
            Id = p.Id,
            UserId = p.UserId,
            DocumentType = p.DocumentType,
            DocumentNumber = p.DocumentNumber,
            UseAsPhotoId = p.UseAsPhotoId,
            UseAsDateOfBirthProof = p.UseAsDateOfBirthProof,
            UseAsCurrentAddressProof = p.UseAsCurrentAddressProof,
            UseAsPermanentAddressProof = p.UseAsPermanentAddressProof,
            UploadedAtUtc = p.UploadedAtUtc,
            IsVerified = p.IsVerified,
            VerifiedByAdminId = p.VerifiedByAdminId,
            VerifiedBy = p.VerifiedBy,
            FilePath = p.FilePath
        };

        // =========================
        // Queries
        // =========================
        [HttpGet]
        public async Task<ActionResult<Result<IEnumerable<IdProofDto>>>> GetAll()
        {
            var result = await _repository.GetAllAsync();
            if (!result.Success)
                return StatusCode(500, result);

            var dtoResult = new Result<IEnumerable<IdProofDto>>
            {
                Success = true,
                Data = result.Data!.Select(ToDto),
                Message = result.Message
            };

            return Ok(dtoResult);
        }

        [HttpGet("user/{userId:guid}")]
        public async Task<ActionResult<Result<IEnumerable<IdProofDto>>>> GetByUser(Guid userId)
        {
            var result = await _repository.GetByUserAsync(userId);
            if (!result.Success)
                return StatusCode(500, result);

            var dtoResult = new Result<IEnumerable<IdProofDto>>
            {
                Success = true,
                Data = result.Data!.Select(ToDto),
                Message = result.Message
            };

            return Ok(dtoResult);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<Result<IdProofDto>>> Get(int id)
        {
            var result = await _repository.GetByIdAsync(id);
            if (!result.Success)
            {
                if (result.Errors?.Any(e => e.ErrorCode == 404) == true)
                    return NotFound(result);
                return StatusCode(500, result);
            }

            var dtoResult = new Result<IdProofDto>
            {
                Success = true,
                Data = ToDto(result.Data!),
                Message = result.Message
            };

            return Ok(dtoResult);
        }

        [HttpGet("{id:int}/view")]
        public async Task<IActionResult> ViewFile(int id)
        {
            var result = await _repository.GetByIdAsync(id);
            if (!result.Success || result.Data == null)
                return NotFound(new { Message = "ID proof not found" });

            var entity = result.Data;
            var (physical, ct) = GetPhysicalPath(entity);
            if (!System.IO.File.Exists(physical))
                return NotFound(new { Message = "File missing." });

            // Enhanced content type detection
            string contentType = DetermineContentType(entity, physical);

            return PhysicalFile(physical, contentType);
        }

        [HttpGet("{id:int}/download")]
        public async Task<IActionResult> Download(int id)
        {
            var result = await _repository.GetByIdAsync(id);
            if (!result.Success || result.Data == null)
                return NotFound(new { Message = "ID proof not found" });

            var entity = result.Data;
            var (physical, ct) = GetPhysicalPath(entity);
            if (!System.IO.File.Exists(physical))
                return NotFound(new { Message = "File missing." });

            var bytes = await System.IO.File.ReadAllBytesAsync(physical);
            
            // Enhanced content type detection
            string contentType = DetermineContentType(entity, physical);
            
            // Enhanced filename handling
            var fileName = DetermineFileName(entity, physical);
            
            return File(bytes, contentType, fileName);
        }

        // =========================
        // Create
        // =========================
        [HttpPost]
        public async Task<ActionResult<Result<IdProofDto>>> Create([FromForm] IdProofCreateDto dto)
        {
            // User validation
            var userValidation = await ValidateUserExistsAsync(dto.UserId);
            if (userValidation != null) return userValidation;

            // File validation
            var fileValidation = _repository.ValidateFile(dto.Image);
            if (!fileValidation.Success)
                return BadRequest(fileValidation);

            // Document type validation
            var documentTypeValidation = _repository.ValidateDocumentType(dto.DocumentType);
            if (!documentTypeValidation.Success)
                return BadRequest(documentTypeValidation);

            // Get normalized document type
            var normalizedResult = _repository.GetNormalizedDocumentType(dto.DocumentType);
            if (!normalizedResult.Success)
                return BadRequest(normalizedResult);

            var normalizedDocumentType = normalizedResult.Data!;

            // Document number validation
            var documentNumberValidation = _repository.ValidateDocumentNumber(normalizedDocumentType, dto.DocumentNumber);
            if (!documentNumberValidation.Success)
                return BadRequest(documentNumberValidation);

            // Business rules validation (pass file so duplication checks can run)
            var businessRulesValidation = await _repository.ValidateCreateBusinessRulesAsync(
                dto.UserId, dto.DocumentType, dto.DocumentNumber, dto.Image);
            if (!businessRulesValidation.Success)
                return BadRequest(businessRulesValidation);

            // Save file and create entity
            var relative = await SaveFileAsync(dto.Image);
            var entity = new IdProof
            {
                UserId = dto.UserId,
                DocumentType = normalizedDocumentType,
                DocumentNumber = dto.DocumentNumber.Trim().ToUpper(),
                UseAsPhotoId = dto.UseAsPhotoId,
                UseAsDateOfBirthProof = dto.UseAsDateOfBirthProof,
                UseAsCurrentAddressProof = dto.UseAsCurrentAddressProof,
                UseAsPermanentAddressProof = dto.UseAsPermanentAddressProof,
                FilePath = relative,
                OriginalFileName = dto.Image.FileName,
                ContentType = dto.Image.ContentType,
                FileSizeBytes = dto.Image.Length
            };

            var createResult = await _repository.AddAsync(entity);
            if (!createResult.Success)
                return StatusCode(500, createResult);

            var dtoResult = new Result<IdProofDto>
            {
                Success = true,
                Data = ToDto(createResult.Data!),
                Message = createResult.Message
            };

            return CreatedAtAction(nameof(Get), new { id = createResult.Data!.Id }, dtoResult);
        }

        // =========================
        // Update – dual endpoints, shared core
        // =========================

        // JSON updates (no file). Send Content-Type: application/json
        //[HttpPut("{id:int}")]
        //[Consumes("application/json")]
        //public Task<ActionResult<Result<IdProofDto>>> UpdateJson(int id, [FromBody] IdProofUpdateDto dto)
        //    => UpdateCore(id, dto);

        

        [HttpPut("{id:int}")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(15_000_000)]
        public async Task<ActionResult<Result<IdProofDto>>> Update(int id, [FromForm] IdProofUpdateDto dto)
        {
            var getResult = await _repository.GetByIdAsync(id);
            if (!getResult.Success)
            {
                if (getResult.Errors?.Any(e => e.ErrorCode == 404) == true)
                    return NotFound(getResult);
                return StatusCode(500, getResult);
            }

            var entity = getResult.Data!;

            // Basic required fields
            if (string.IsNullOrWhiteSpace(dto.DocumentType) || string.IsNullOrWhiteSpace(dto.DocumentNumber))
            {
                return BadRequest(new Result<bool>
                {
                    Success = false,
                    Message = "DocumentType and DocumentNumber are required.",
                    Errors = new List<Errors> { new() { ErrorMessage = "DocumentType and DocumentNumber are required.", ErrorCode = 400 } }
                });
            }

            // Validate & normalize type
            var typeValidation = _repository.ValidateDocumentType(dto.DocumentType);
            if (!typeValidation.Success) return BadRequest(typeValidation);

            var normalizedType = _repository.GetNormalizedDocumentType(dto.DocumentType);
            if (!normalizedType.Success) return BadRequest(normalizedType);
            var documentType = normalizedType.Data!;

            // Validate number against normalized type
            var numberValidation = _repository.ValidateDocumentNumber(documentType, dto.DocumentNumber);
            if (!numberValidation.Success) return BadRequest(numberValidation);

            // Track whether we'll replace the file
            bool replacingFile = false;
            string? newRelative = null;
            string? oldPhysical = null;

            // If a new file is uploaded, validate + stage it
            if (dto.NewImage is { Length: > 0 })
            {
                var fileValidation = _repository.ValidateFile(dto.NewImage);
                if (!fileValidation.Success) return BadRequest(fileValidation);

                newRelative = await SaveFileAsync(dto.NewImage);

                // keep current physical path for cleanup only after successful DB save
                (oldPhysical, _) = GetPhysicalPath(entity);

                // assign file fields now
                entity.FilePath = newRelative;
                entity.OriginalFileName = string.IsNullOrWhiteSpace(dto.NewImage.FileName)
                    ? "upload"
                    : dto.NewImage.FileName;
                entity.ContentType = string.IsNullOrWhiteSpace(dto.NewImage.ContentType)
                    ? "application/octet-stream"
                    : dto.NewImage.ContentType;
                entity.FileSizeBytes = dto.NewImage.Length;

                replacingFile = true;
            }
            // else: do NOT touch file fields

            // Non-file fields
            entity.DocumentType = documentType;
            entity.DocumentNumber = dto.DocumentNumber.Trim().ToUpperInvariant();
            entity.UseAsPhotoId = dto.UseAsPhotoId;
            entity.UseAsDateOfBirthProof = dto.UseAsDateOfBirthProof;
            entity.UseAsCurrentAddressProof = dto.UseAsCurrentAddressProof;
            entity.UseAsPermanentAddressProof = dto.UseAsPermanentAddressProof;

            // Business rules (pass the file if present)
            var biz = await _repository.ValidateUpdateBusinessRulesAsync(
                id,
                entity.UserId,
                documentType,
                dto.DocumentNumber,
                dto.NewImage
            );
            if (!biz.Success)
            {
                // clean up staged file if validation failed
                if (replacingFile && newRelative != null)
                {
                    var root = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                    var newPhysical = Path.Combine(root, newRelative.TrimStart('/', '\\').Replace("/", Path.DirectorySeparatorChar.ToString()));
                    if (System.IO.File.Exists(newPhysical)) System.IO.File.Delete(newPhysical);
                }
                return BadRequest(biz);
            }

            // Persist
            var updateResult = await _repository.UpdateAsync(entity);

            if (!updateResult.Success)
            {
                // clean up new file if DB save failed
                if (replacingFile && newRelative != null)
                {
                    var root = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                    var newPhysical = Path.Combine(root, newRelative.TrimStart('/', '\\').Replace("/", Path.DirectorySeparatorChar.ToString()));
                    if (System.IO.File.Exists(newPhysical)) System.IO.File.Delete(newPhysical);
                }
                return StatusCode(500, updateResult);
            }

            // after successful save, delete old file if we replaced it
            if (replacingFile && oldPhysical != null && System.IO.File.Exists(oldPhysical))
            {
                try { System.IO.File.Delete(oldPhysical); } catch { /* ignore */ }
            }

            var dtoResult = new Result<IdProofDto>
            {
                Success = true,
                Data = ToDto(updateResult.Data!),
                Message = updateResult.Message
            };

            return Ok(dtoResult);
        }


        // =========================
        // Verify
        // =========================
        [HttpPut("{id:int}/verify")]
        public async Task<ActionResult<Result<IdProofDto>>> Verify(int id, [FromBody] IdProofVerifyDto dto)
        {
            // Admin validation
            var adminValidation = await AdminValidation.ValidateAdminAsync(_userClient, dto.AdminId);
            if (adminValidation != null) return adminValidation;

            var verifyResult = await _repository.VerifyAsync(id, dto.UserId, dto.AdminId, dto.VerifierName);
            if (!verifyResult.Success)
            {
                if (verifyResult.Errors?.Any(e => e.ErrorCode == 404) == true)
                    return NotFound(verifyResult);
                return BadRequest(verifyResult);
            }

            var dtoResult = new Result<IdProofDto>
            {
                Success = true,
                Data = ToDto(verifyResult.Data!),
                Message = verifyResult.Message
            };

            return Ok(dtoResult);
        }

        // =========================
        // Delete
        // =========================
        [HttpDelete("{id:int}")]
        public async Task<ActionResult<Result<bool>>> Delete(int id)
        {
            var getResult = await _repository.GetByIdAsync(id);
            if (!getResult.Success)
            {
                if (getResult.Errors?.Any(e => e.ErrorCode == 404) == true)
                    return NotFound(getResult);
                return StatusCode(500, getResult);
            }

            var entity = getResult.Data!;
            var (physical, _) = GetPhysicalPath(entity);
            if (System.IO.File.Exists(physical))
                System.IO.File.Delete(physical);

            var deleteResult = await _repository.DeleteAsync(id);
            return deleteResult.Success ? Ok(deleteResult) : StatusCode(500, deleteResult);
        }

        // =========================
        // Extras
        // =========================
        [HttpGet("user/{userId:guid}/available-types")]
        public async Task<ActionResult<Result<object>>> GetAvailableDocumentTypes(Guid userId)
        {
            var result = await _repository.GetAvailableDocumentTypesAsync(userId);
            return result.Success ? Ok(result) : StatusCode(500, result);
        }

        [HttpGet("user/{userId:guid}/stats")]
        public async Task<ActionResult<Result<object>>> GetUserStats(Guid userId)
        {
            var result = await _repository.GetUserStatsAsync(userId);
            return result.Success ? Ok(result) : StatusCode(500, result);
        }

        // =========================
        // Helpers
        // =========================
        private (string physical, string? ct) GetPhysicalPath(IdProof p)
        {
            var root = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var physical = Path.Combine(root, p.FilePath.TrimStart('/', '\\')
                .Replace("/", Path.DirectorySeparatorChar.ToString()));
            return (physical, p.ContentType);
        }

        private async Task<string> SaveFileAsync(IFormFile file)
        {
            var root = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var folder = Path.Combine("uploads", "idproofs",
                DateTime.UtcNow.Year.ToString(),
                DateTime.UtcNow.Month.ToString("00"));
            var fullFolder = Path.Combine(root, folder);
            Directory.CreateDirectory(fullFolder);

            var safeName = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName)}";
            var fullPath = Path.Combine(fullFolder, safeName);
            await using var fs = System.IO.File.Create(fullPath);
            await file.CopyToAsync(fs);

            return "/" + Path.Combine(folder, safeName).Replace("\\", "/");
        }

        private async Task<ActionResult?> ValidateUserExistsAsync(Guid userId)
        {
            if (userId == Guid.Empty)
            {
                var errorResult = new Result<bool>
                {
                    Success = false,
                    Message = "Invalid userId format.",
                    Errors = new List<Errors>
                    {
                        new() { ErrorMessage = "Invalid userId format.", ErrorCode = 400, ErrorKey = "USER_ID_MALFORMED" }
                    }
                };
                return BadRequest(errorResult);
            }

            var result = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{userId}");
            if (!result.Success || !result.Data)
            {
                var errorResult = new Result<bool>
                {
                    Success = false,
                    Message = "Invalid userId. The specified user does not exist.",
                    Errors = new List<Errors>
                    {
                        new() { ErrorMessage = $"User with ID {userId} does not exist.", ErrorCode = 400, ErrorKey = "USER_NOT_FOUND" }
                    }
                };
                return BadRequest(errorResult);
            }
            return null;
        }

        private string DetermineContentType(IdProof entity, string physicalPath)
        {
            // First, try to use the stored content type if it's valid
            if (!string.IsNullOrEmpty(entity.ContentType) && 
                entity.ContentType != "application/octet-stream" &&
                !entity.ContentType.Contains("boundary")) // Exclude multipart form data content types
            {
                return entity.ContentType;
            }

            // Fall back to extension-based detection
            var extension = Path.GetExtension(entity.OriginalFileName ?? physicalPath).ToLowerInvariant();
            
            return extension switch
            {
                ".pdf" => "application/pdf",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".gif" => "image/gif",
                ".bmp" => "image/bmp",
                ".tiff" or ".tif" => "image/tiff",
                ".webp" => "image/webp",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                _ => "application/octet-stream"
            };
        }

        private string DetermineFileName(IdProof entity, string physicalPath)
        {
            // Use original filename if available and has extension
            if (!string.IsNullOrEmpty(entity.OriginalFileName) && 
                Path.HasExtension(entity.OriginalFileName))
            {
                return entity.OriginalFileName;
            }

            // Generate filename with proper extension
            var extension = Path.GetExtension(physicalPath);
            if (string.IsNullOrEmpty(extension) && !string.IsNullOrEmpty(entity.OriginalFileName))
            {
                extension = Path.GetExtension(entity.OriginalFileName);
            }
            
            return $"idproof_{entity.Id}_{entity.DocumentType?.Replace(" ", "_")}{extension}";
        }
    }
}
