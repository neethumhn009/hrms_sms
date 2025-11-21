using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CertificationsController : ControllerBase
    {
        private readonly ICertificationRepository _repository;

        public CertificationsController(ICertificationRepository repository)
        {
            _repository = repository;
        }

        private static CertificationDto ToDto(Certification c) => new()
        {
            Id = c.Id,
            UserId = c.UserId,
            CourseType = c.CourseType,
            CertificationTitle = c.CertificationTitle,
            UploadedAtUtc = c.UploadedAtUtc,
            IsVerified = c.IsVerified,
            VerifiedByAdminId = c.VerifiedByAdminId,
            VerifiedBy = c.VerifiedBy,
            FilePath = c.FilePath
        };

        [HttpGet]
        public async Task<ActionResult<Result<IEnumerable<CertificationDto>>>> GetAll()
        {
            var result = await _repository.GetAllAsync();
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<IEnumerable<CertificationDto>>
            {
                Success = true,
                Data = result.Data?.Select(ToDto),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(dtoResult);
        }

        [HttpGet("user/{userId:guid}")]
        public async Task<ActionResult<Result<IEnumerable<CertificationDto>>>> GetByUser(Guid userId)
        {
            var result = await _repository.GetByUserAsync(userId);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<IEnumerable<CertificationDto>>
            {
                Success = true,
                Data = result.Data?.Select(ToDto),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(dtoResult);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<Result<CertificationDto?>>> Get(int id)
        {
            var result = await _repository.GetByIdAsync(id);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            if (result.Data == null)
            {
                return NotFound(new Result<CertificationDto?>
                {
                    Success = false,
                    Data = null,
                    Message = "Certification not found",
                    StatusCode = "404"
                });
            }

            var dtoResult = new Result<CertificationDto?>
            {
                Success = true,
                Data = ToDto(result.Data),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(dtoResult);
        }

        [HttpGet("user/{userId:guid}/stats")]
        public async Task<ActionResult<Result<object>>> GetUserStats(Guid userId)
        {
            var result = await _repository.GetUserStatsAsync(userId);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }

        [HttpGet("{id:int}/view")]
        public async Task<IActionResult> ViewFile(int id)
        {
            var result = await _repository.GetFileForViewAsync(id);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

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
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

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
        [RequestSizeLimit(6_000_000)]
        public async Task<ActionResult<Result<CertificationDto>>> Create([FromForm] CertificationCreateDto dto)
        {
            if (!ModelState.IsValid)
            {
                var errors = string.Join(" ", ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .Where(s => !string.IsNullOrWhiteSpace(s)));

                var badResult = new Result<CertificationDto>
                {
                    Success = false,
                    Data = null,
                    Message = string.IsNullOrWhiteSpace(errors) ? "Validation failed" : errors,
                    StatusCode = "400"
                };

                return BadRequest(badResult);
            }

            var result = await _repository.CreateCertificationAsync(dto);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<CertificationDto>
            {
                Success = true,
                Data = ToDto(result.Data!),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return CreatedAtAction(nameof(Get), new { id = result.Data!.Id }, dtoResult);
        }

        [HttpPut("{id:int}")]
        [RequestSizeLimit(6_000_000)]
        public async Task<ActionResult<Result<CertificationDto>>> Update(int id, [FromForm] CertificationUpdateDto dto)
        {
            var result = await _repository.UpdateCertificationAsync(id, dto);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            if (result.Data == null)
            {
                return NotFound(new Result<CertificationDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Certification not found",
                    StatusCode = "404"
                });
            }

            var dtoResult = new Result<CertificationDto>
            {
                Success = true,
                Data = ToDto(result.Data),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(dtoResult);
        }

        [HttpPut("{id:int}/verify")]
        public async Task<ActionResult<Result<CertificationDto>>> Verify(int id, [FromBody] CertificationVerifyDto dto)
        {
            var result = await _repository.VerifyCertificationAsync(id, dto.UserId, dto.AdminId, dto.VerifierName);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            if (result.Data == null)
            {
                return NotFound(new Result<CertificationDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Certification not found or verification failed",
                    StatusCode = "404"
                });
            }

            var dtoResult = new Result<CertificationDto>
            {
                Success = true,
                Data = ToDto(result.Data),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(dtoResult);
        }

        [HttpDelete("{id:int}")]
        public async Task<ActionResult<Result<object>>> Delete(int id)
        {
            var result = await _repository.DeleteWithFileAsync(id);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }

        [HttpDelete("user/{userId:guid}/cleanup-old")]
        public async Task<ActionResult<Result<object>>> CleanupOldCertifications(Guid userId)
        {
            var result = await _repository.CleanupOldCertificationsAsync(userId);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }

        [HttpGet("validation-rules")]
        public ActionResult<Result<object>> GetValidationRules()
        {
            var result = _repository.GetValidationRules();
            return Ok(result);
        }

        // Optional: Add separate admin validation endpoint
        [HttpPost("validate-admin")]
        public async Task<ActionResult<Result<object>>> ValidateAdmin([FromBody] AdminValidationDto dto)
        {
            try
            {
                var (isValid, errorMessage) = await _repository.ValidateAdminUserAsync(dto.AdminId);
                
                var result = new Result<object>
                {
                    Success = true,
                    Data = new
                    {
                        IsValid = isValid,
                        Message = isValid ? "Admin validation successful" : errorMessage,
                        AdminId = dto.AdminId
                    },
                    Message = "Admin validation completed",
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
                    Message = $"Error during admin validation: {ex.Message}",
                    StatusCode = "500"
                };

                return StatusCode(500, errorResult);
            }
        }
    }

    // DTO for admin validation endpoint
    public class AdminValidationDto
    {
        public Guid AdminId { get; set; }
    }
}