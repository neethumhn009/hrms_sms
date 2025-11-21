using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class WorkDetailsController : ControllerBase
    {
        private readonly IWorkDetailRepository _repository;

        public WorkDetailsController(IWorkDetailRepository repository)
        {
            _repository = repository;
        }

        private static WorkDetailDTO ToDto(WorkDetail w) => new()
        {
            Id = w.Id,
            UserId = w.UserId,
            CompanyName = w.CompanyName,
            Description = w.Description,
            DocumentType = w.DocumentType,
            UploadedAtUtc = w.UploadedAtUtc,
            IsVerified = w.IsVerified,
            VerifiedByAdminId = w.VerifiedByAdminId,
            VerifiedBy = w.VerifiedBy,
            FilePath = w.FilePath
        };

        [HttpGet]
        public async Task<ActionResult<Result<IEnumerable<WorkDetailDTO>>>> GetAll()
        {
            var result = await _repository.GetAllAsync();
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            var dtoResult = new Result<IEnumerable<WorkDetailDTO>>
            {
                Success = true,
                Data = result.Data?.Select(ToDto),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(dtoResult);
        }

        [HttpGet("user/{userId:guid}")]
        public async Task<ActionResult<Result<IEnumerable<WorkDetailDTO>>>> GetByUser(Guid userId)
        {
            var result = await _repository.GetByUserAsync(userId);
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            var dtoResult = new Result<IEnumerable<WorkDetailDTO>>
            {
                Success = true,
                Data = result.Data?.Select(ToDto),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(dtoResult);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<Result<WorkDetailDTO?>>> Get(int id)
        {
            var result = await _repository.GetByIdAsync(id);
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            if (result.Data == null)
            {
                return NotFound(new Result<WorkDetailDTO?>
                {
                    Success = false,
                    Data = null,
                    Message = "Work detail not found",
                    StatusCode = "404"
                });
            }

            var dtoResult = new Result<WorkDetailDTO?>
            {
                Success = true,
                Data = ToDto(result.Data),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(dtoResult);
        }

        [HttpGet("{id:int}/view")]
        public async Task<IActionResult> ViewFile(int id)
        {
            var result = await _repository.GetFileForViewAsync(id);
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            if (string.IsNullOrEmpty(result.Data.physical))
            {
                return NotFound(new Result<string>
                {
                    Success = false,
                    Data = null,
                    Message = "File not found or missing",
                    StatusCode = "404"
                });
            }

            return PhysicalFile(result.Data.physical, result.Data.contentType ?? "application/octet-stream");
        }

        [HttpGet("{id:int}/download")]
        public async Task<IActionResult> Download(int id)
        {
            var result = await _repository.GetFileForDownloadAsync(id);
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            if (result.Data == null)
            {
                return NotFound(new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = "File not found or missing",
                    StatusCode = "404"
                });
            }
            
            var (content, contentType, fileName) = result.Data.Value;
            return File(content, contentType ?? "application/octet-stream", fileName);
        }

        [HttpPost]
        [RequestSizeLimit(15_000_000)]
        public async Task<ActionResult<Result<WorkDetailDTO>>> Create([FromForm] WorkDetailCreateDTO dto)
        {
            var result = await _repository.CreateWorkDetailWithValidationAsync(
                dto.UserId, dto.CompanyName, dto.Description, dto.DocumentType, dto.File);
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            var dtoResult = new Result<WorkDetailDTO>
            {
                Success = true,
                Data = ToDto(result.Data!),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return CreatedAtAction(nameof(Get), new { id = result.Data!.Id }, dtoResult);
        }

        [HttpPut("{id:int}")]
        [RequestSizeLimit(15_000_000)]
        public async Task<ActionResult<Result<WorkDetailDTO>>> Update(int id, [FromForm] WorkDetailUpdateDTO dto)
        {
            var result = await _repository.UpdateWorkDetailAsync(
                id, dto.CompanyName, dto.Description, dto.DocumentType, dto.NewFile);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            if (result.Data == null)
            {
                return NotFound(new Result<WorkDetailDTO>
                {
                    Success = false,
                    Data = null,
                    Message = "Work detail not found",
                    StatusCode = "404"
                });
            }

            var dtoResult = new Result<WorkDetailDTO>
            {
                Success = true,
                Data = ToDto(result.Data),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(dtoResult);
        }

        [HttpPut("{id:int}/verify")]
        public async Task<ActionResult<Result<WorkDetailDTO>>> Verify(int id, [FromBody] WorkDetailVerifyDTO dto)
        {
            var result = await _repository.VerifyAsync(id, dto.UserId, dto.AdminId, dto.VerifierName);
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            if (result.Data == null)
            {
                return NotFound(new Result<WorkDetailDTO>
                {
                    Success = false,
                    Data = null,
                    Message = "Work detail not found or verification failed",
                    StatusCode = "404"
                });
            }

            var dtoResult = new Result<WorkDetailDTO>
            {
                Success = true,
                Data = ToDto(result.Data),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(dtoResult);
        }

        [HttpDelete("{id:int}")]
        public async Task<ActionResult<Result<bool>>> Delete(int id)
        {
            var result = await _repository.DeleteWithFileAsync(id);
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        [HttpGet("user/{userId:guid}/stats")]
        public async Task<ActionResult<Result<object>>> GetUserStats(Guid userId)
        {
            var result = await _repository.GetUserStatsAsync(userId);
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        [HttpDelete("user/{userId:guid}/cleanup")]
        public async Task<ActionResult<Result<object>>> CleanupUserFiles(Guid userId)
        {
            var result = await _repository.CleanupUserFilesAsync(userId);
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            var responseResult = new Result<object>
            {
                Success = true,
                Data = new { Message = $"Cleaned up {result.Data} old files.", DeletedCount = result.Data },
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(responseResult);
        }

        // BULK OPERATIONS WITH GENERIC USER VALIDATION
        [HttpPost("bulk-validate-users")]
        public async Task<ActionResult<Result<object>>> BulkValidateUsers([FromBody] BulkUserValidationDto dto)
        {
            try
            {
                var (isValid, errorMessage, invalidUserIds) = await _repository.ValidateUsersExistAsync(dto.UserIds);
                
                var result = new Result<object>
                {
                    Success = true,
                    Data = new
                    {
                        IsValid = isValid,
                        Message = isValid ? "All users are valid" : errorMessage,
                        InvalidUserIds = invalidUserIds,
                        ValidUserCount = dto.UserIds.Count() - invalidUserIds.Count,
                        TotalUserCount = dto.UserIds.Count()
                    },
                    Message = "Bulk user validation completed",
                    StatusCode = "200"
                };

                return Ok(result);
            }
            catch (Exception ex)
            {
                var errorResult = new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error during bulk user validation: {ex.Message}",
                    StatusCode = "500"
                };

                return StatusCode(500, errorResult);
            }
        }
    }

    // DTO for bulk user validation
    public class BulkUserValidationDto
    {
        public required IEnumerable<Guid> UserIds { get; set; }
    }
}