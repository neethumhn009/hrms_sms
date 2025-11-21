using HRMS.Entity.DTO.PenaltyLogDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PenaltyLogsController : ControllerBase
    {
        private readonly IPenaltyLogRepository _repository;
        private readonly ApplicationDbContext _context;
        private readonly ILogger<PenaltyLogsController> _logger;

        public PenaltyLogsController(IPenaltyLogRepository repository, ApplicationDbContext context, ILogger<PenaltyLogsController> logger)
        {
            _context = context;
            _repository = repository;
            _logger = logger; 
        }

        [HttpGet("school/{schoolId}")]
        public async Task<ActionResult<Result<IEnumerable<PenaltyLogResponseDto>>>> GetBySchoolId(int schoolId)
        {
            try
            {
                _logger.LogInformation("Retrieving penalty logs for school {SchoolId}", schoolId);

                if (schoolId <= 0)
                {
                    return BadRequest(new Result<IEnumerable<PenaltyLogResponseDto>>
                    {
                        Success = false,
                        Data = Enumerable.Empty<PenaltyLogResponseDto>(),
                        Message = "schoolId is required.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Invalid schoolId" } }
                    });
                }

                var result = await _repository.GetBySchoolIdAsync(schoolId);

                if (!result.Success)
                {
                    if (result.StatusCode == "500") return StatusCode(500, result);
                    return BadRequest(result);
                }

                _logger.LogInformation("Successfully retrieved {Count} penalty logs for school {SchoolId}", result.Data?.Count() ?? 0, schoolId);
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving penalty logs for school {SchoolId}", schoolId);
                return StatusCode(500, new Result<IEnumerable<PenaltyLogResponseDto>>
                {
                    Success = false,
                    Data = Enumerable.Empty<PenaltyLogResponseDto>(),
                    Message = $"An error occurred while retrieving penalty logs for school {schoolId}",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }



        [HttpGet("{id}")]
        public async Task<ActionResult<PenaltyLogResponseDto>> GetById(int id)
        {
            try
            {
                _logger.LogInformation("Retrieving penalty log with ID {PenaltyLogId}", id);
                var log = await _repository.GetByIdAsync(id);
                if (log == null) 
                {
                    _logger.LogWarning("Penalty log with ID {PenaltyLogId} not found", id);
                    return NotFound(new { message = $"Penalty log with ID {id} not found" });
                }

                // 🔥 FIXED: Properly map the response with null-safe operations
                var response = new PenaltyLogResponseDto
                {
                    Id = log.Id,
                    UserId = log.UserId,
                    FirstName = "Unknown", // Will be populated by enhanced method
                    MiddleName = "Unknown User", // Will be populated by enhanced method
                    LastName = "Unknown", // Will be populated by enhanced method
                    EmployeeId = null, // Will be populated by enhanced method
                    PunchId = log.PunchId,
                    AnomalyType = log.AnomalyType,
                    PenaltyType = log.PenaltyType,
                    IsPenaltyReverted = log.PunchData?.IsPenaltyReverted ?? false, // 🔥 FIXED: Null-safe
                    LeaveType = log.LeaveType,
                    Deduction = log.Deduction,
                    Month = log.Month,
                    CreatedAt = log.CreatedAt,
                    UpdatedAt = log.UpdatedAt,
                    IsApplied = log.PunchData?.IsApplied
                };

                _logger.LogInformation("Successfully retrieved penalty log with ID {PenaltyLogId}", id);
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving penalty log with ID {PenaltyLogId}", id);
                return StatusCode(500, new { message = "An error occurred while retrieving the penalty log", error = ex.Message });
            }
        }

        // 🔥 ENHANCED: GetByUserId with schoolId parameter for proper user lookup
        [HttpGet("user/{userId:guid}")]
        public async Task<ActionResult<IEnumerable<PenaltyLogResponseDto>>> GetByUserId(
            Guid userId, 
            [FromQuery] int? schoolId = null)
        {
            try
            {
                _logger.LogInformation("Retrieving penalty logs for user {UserId} with schoolId {SchoolId}", userId, schoolId);
                var logs = await _repository.GetByUserWithDetailsAsync(userId, schoolId); // Pass schoolId
                
                if (!logs.Any())
                {
                    _logger.LogWarning("No penalty logs found for user {UserId}", userId);
                    return NotFound(new { message = $"No penalty logs found for user {userId}" });
                }

                _logger.LogInformation("Successfully retrieved {Count} penalty logs for user {UserId}", logs.Count(), userId);
                return Ok(logs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving penalty logs for user {UserId}", userId);
                return StatusCode(500, new { message = "An error occurred while retrieving penalty logs", error = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<PenaltyLogResponseDto>> Update(int id, PenaltyLogUpdateDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                _logger.LogInformation("Updating penalty log with ID {PenaltyLogId}", id);
                
                // Validate the penalty log exists first
                var existingLog = await _repository.GetByIdAsync(id);
                if (existingLog == null)
                {
                    _logger.LogWarning("Penalty log with ID {PenaltyLogId} not found for update", id);
                    return NotFound(new { message = $"Penalty log with ID {id} not found" });
                }

                var penaltyLog = new PenaltyLog
                {
                    Id = id, // Include the ID for the update
                    AnomalyType = dto.AnomalyType,
                    PenaltyType = dto.PenaltyType,
                    LeaveType = dto.LeaveType,
                    Deduction = dto.Deduction,
                    Month = dto.Month,
                    UpdatedAt = DateTime.UtcNow // Update the timestamp
                };

                var updated = await _repository.UpdateAsync(id, penaltyLog);
                if (updated == null) 
                {
                    _logger.LogWarning("Failed to update penalty log with ID {PenaltyLogId}", id);
                    return NotFound(new { message = $"Failed to update penalty log with ID {id}" });
                }

                // Return the updated penalty log object
                var response = new PenaltyLogResponseDto
                {
                    Id = updated.Id,
                    UserId = updated.UserId,
                    FirstName = "Unknown User", // Note: Consider enhancing this to fetch user details
                    MiddleName = "Unknown User",
                    LastName = "Unknown User",
                    EmployeeId = null, // Note: Consider enhancing this to fetch employee ID
                    PunchId = updated.PunchId,
                    AnomalyType = updated.AnomalyType,
                    PenaltyType = updated.PenaltyType,
                    IsPenaltyReverted = updated.PunchData?.IsPenaltyReverted ?? false, // 🔥 FIXED: Null-safe
                    LeaveType = updated.LeaveType,
                    Deduction = updated.Deduction,
                    Month = updated.Month,
                    CreatedAt = updated.CreatedAt,
                    UpdatedAt = updated.UpdatedAt,
                    IsApplied = updated.PunchData?.IsApplied
                };

                _logger.LogInformation("Successfully updated penalty log with ID {PenaltyLogId}", id);
                return Ok(new {
                    message = "Penalty log updated successfully",
                    data = response,
                    updatedAt = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating penalty log with ID {PenaltyLogId}", id);
                return StatusCode(500, new { message = "An error occurred while updating the penalty log", error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                _logger.LogInformation("Deleting penalty log with ID {PenaltyLogId}", id);
                
                // Get the penalty log first to include details in response
                var existingLog = await _repository.GetByIdAsync(id);
                if (existingLog == null)
                {
                    _logger.LogWarning("Penalty log with ID {PenaltyLogId} not found for deletion", id);
                    return NotFound(new { 
                        message = $"Penalty log with ID {id} not found",
                        penaltyLogId = id
                    });
                }

                var deleted = await _repository.DeleteAsync(id);
                if (!deleted) 
                {
                    _logger.LogWarning("Failed to delete penalty log with ID {PenaltyLogId}", id);
                    return NotFound(new { 
                        message = $"Failed to delete penalty log with ID {id}",
                        penaltyLogId = id
                    });
                }

                _logger.LogInformation("Successfully deleted penalty log with ID {PenaltyLogId}", id);
                return Ok(new { 
                    message = "Penalty log deleted successfully",
                    penaltyLogId = id,
                    deletedAt = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting penalty log with ID {PenaltyLogId}", id);
                return StatusCode(500, new { message = "An error occurred while deleting the penalty log", error = ex.Message });
            }
        }
    }
}
