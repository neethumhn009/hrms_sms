using HRMS.Entity.DTO;
using HRMS.Entity.DTO.AttendanceRuleDTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SMSystem.Entity.ModelDTO.AssignAttendanceRuleDto;

namespace HRMS.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AttendanceRuleController : ControllerBase
    {
        private readonly IAttendanceRuleRepository _repository;
        private readonly ApplicationDbContext _context;
        private readonly ILogger<AttendanceRuleController> _logger;
        private readonly IAssignRuleRepository _assignRuleRepo;

        public AttendanceRuleController(IAttendanceRuleRepository repository, ApplicationDbContext context, ILogger<AttendanceRuleController> logger, IAssignRuleRepository assignRuleRepo)
        {
            _repository = repository;
            _context = context;
            _logger = logger;
            _assignRuleRepo = assignRuleRepo;
        }

        [HttpGet]
        public async Task<ActionResult<Result<IEnumerable<AttendanceRuleResponseDto>>>> GetAll(
        [FromQuery] Guid adminId,
        [FromQuery] int schoolId)
        {
            _logger.LogInformation("GetAll attendance rules requested (adminId={AdminId}, schoolId={SchoolId}, filterSchoolId={FilterSchoolId})",
                adminId, schoolId);

            // Simple guardrails at controller-level (repo also validates)
            if (adminId == Guid.Empty)
            {
                return BadRequest(new Result<IEnumerable<AttendanceRuleResponseDto>>
                {
                    Success = false,
                    Message = "adminId is required.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "adminId is required." } }
                });
            }

            if (schoolId <= 0)
            {
                return BadRequest(new Result<IEnumerable<AttendanceRuleResponseDto>>
                {
                    Success = false,
                    Message = "schoolId is required.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "schoolId is required." } }
                });
            }

            var result = await _repository.GetAllAsync(adminId, schoolId);

            if (!result.Success)
            {
                if (result.StatusCode == "403") return StatusCode(403, result);
                if (result.StatusCode == "500") return StatusCode(500, result);
                return BadRequest(result);
            }

            return Ok(result);
        }



        [HttpGet("{id}")]
        public async Task<ActionResult<Result<AttendanceRuleResponseDto>>> GetById(int id)
        {
            var rule = await _repository.GetByIdAsync(id);
            if (rule == null)
                return NotFound(new Result<AttendanceRuleResponseDto>
                {
                    Success = false,
                    Message = "Attendance rule not found.",
                    StatusCode = "404",
                    Errors = new List<Errors> { new() { ErrorMessage = $"Attendance rule with id {id} does not exist." } }
                });

            var response = new AttendanceRuleResponseDto
            {
                Id = rule.Id,
                SchoolId = rule.SchoolId,
                RuleName = rule.RuleName,
                Description = rule.Description,
                InTime = rule.InTime,
                OutTime = rule.OutTime,
                EnableAnomalyTracking = rule.EnableAnomalyTracking,
                AnomalyDeductionPerAnomaly = rule.AnomalyDeductionPerAnomaly,
                AbsentDeductionPerAbsent = rule.AbsentDeductionPerAbsent,
                InGracePeriod = rule.InGracePeriod,
                OutGracePeriod = rule.OutGracePeriod,
                FullHours = rule.FullHours,
                FullMinutes = rule.FullMinutes,
                HalfHours = rule.HalfHours,
                HalfMinutes = rule.HalfMinutes,
                EnableOverTime = rule.EnableOverTime
            };

            return Ok(new Result<AttendanceRuleResponseDto>
            {
                Success = true,
                Data = response,
                Message = "Attendance rule retrieved successfully.",
                StatusCode = "200"
            });
        }

        [HttpPost]
        public async Task<ActionResult<Result<AttendanceRuleResponseDto>>> Create([FromBody] AttendanceRuleRequestDto dto)
        {
            _logger.LogInformation("Creating new attendance rule with name '{RuleName}'", dto.RuleName);

            try
            {
                // Model validation
                if (!ModelState.IsValid)
                {
                    var errors = ModelState
                        .Where(x => x.Value?.Errors.Count > 0)
                        .SelectMany(x => x.Value!.Errors.Select(e => new Errors { ErrorMessage = e.ErrorMessage }))
                        .ToList();

                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "Validation failed",
                        StatusCode = "400",
                        Errors = errors
                    });
                }

                // ----- Time validations (unchanged) -----
                var totalHours = (dto.FullHours ?? 0) + (dto.HalfHours ?? 0);
                var totalMinutes = (dto.FullMinutes ?? 0) + (dto.HalfMinutes ?? 0);
                var totalTime = TimeSpan.FromHours(totalHours) + TimeSpan.FromMinutes(totalMinutes);

                if (totalTime > TimeSpan.FromHours(24))
                {
                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "Total working duration (Full + Half) cannot exceed 24 hours.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "WorkingHours" } }
                    });
                }

                if (dto.FullHours < 0 || dto.FullMinutes < 0 || dto.HalfHours < 0 || dto.HalfMinutes < 0)
                {
                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "Time values cannot be negative.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "TimeValues" } }
                    });
                }

                if (dto.FullHours == dto.HalfHours && dto.FullMinutes == dto.HalfMinutes)
                {
                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "Full time and Half time cannot be identical.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "TimeValues" } }
                    });
                }

                if ((dto.FullHours ?? 0) == 0 && (dto.FullMinutes ?? 0) == 0 &&
                    (dto.HalfHours ?? 0) == 0 && (dto.HalfMinutes ?? 0) == 0)
                {
                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "All time fields cannot be zero.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "TimeValues" } }
                    });
                }

                // ----- Duplicate check (fixed AbsentDeductionPerAbsent comparison) -----
                var duplicateRule = await _context.AttendanceRules.FirstOrDefaultAsync(r =>
                    r.SchoolId == dto.SchoolId &&
                    r.RuleName == dto.RuleName &&
                    r.InTime == dto.InTime &&
                    r.OutTime == dto.OutTime &&
                    r.FullHours == dto.FullHours &&
                    r.FullMinutes == dto.FullMinutes &&
                    r.HalfHours == dto.HalfHours &&
                    r.HalfMinutes == dto.HalfMinutes &&
                    r.EnableAnomalyTracking == dto.EnableAnomalyTracking &&
                    r.AnomalyDeductionPerAnomaly == (dto.EnableAnomalyTracking ? dto.AnomalyDeductionPerAnomaly : null) &&
                    r.AbsentDeductionPerAbsent == dto.AbsentDeductionPerAbsent &&
                    r.InGracePeriod == dto.InGracePeriod &&
                    r.OutGracePeriod == dto.OutGracePeriod &&
                    r.EnableOverTime == dto.EnableOverTime
                );

                if (duplicateRule != null)
                {
                    _logger.LogWarning("Duplicate attendance rule detected for rule name '{RuleName}' with ID {ExistingRuleId}", dto.RuleName, duplicateRule.Id);
                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "An attendance rule with identical data already exists.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Duplicate attendance rule" } }
                    });
                }

                // ----- Anomaly validations (range aligned to 0.01–2.00) -----
                if (dto.EnableAnomalyTracking)
                {
                    if (!dto.AnomalyDeductionPerAnomaly.HasValue)
                    {
                        return BadRequest(new Result<AttendanceRuleResponseDto>
                        {
                            Success = false,
                            Message = "anomalyDeductionPerAnomaly is required when enableAnomalyTracking is true.",
                            StatusCode = "400",
                            Errors = new List<Errors> { new() { ErrorMessage = "anomalyDeductionPerAnomaly is required" } }
                        });
                    }
                    if (dto.AnomalyDeductionPerAnomaly < 0.01m || dto.AnomalyDeductionPerAnomaly >5.00m)
                    {
                        return BadRequest(new Result<AttendanceRuleResponseDto>
                        {
                            Success = false,
                            Message = "anomalyDeductionPerAnomaly must be between 0.01 and 5.00.",
                            StatusCode = "400",
                            Errors = new List<Errors> { new() { ErrorMessage = "Invalid anomalyDeductionPerAnomaly range" } }
                        });
                    }
                }
                else
                {
                    if (dto.AnomalyDeductionPerAnomaly.HasValue)
                    {
                        return BadRequest(new Result<AttendanceRuleResponseDto>
                        {
                            Success = false,
                            Message = "anomalyDeductionPerAnomaly is not allowed when enableAnomalyTracking is false.",
                            StatusCode = "400",
                            Errors = new List<Errors> { new() { ErrorMessage = "anomalyDeductionPerAnomaly disallowed when tracking disabled" } }
                        });
                    }
                }

                // ----- Absent validations (range aligned to 0.01–2.00) -----
                if (dto.AbsentDeductionPerAbsent < 0.01m || dto.AbsentDeductionPerAbsent > 5.00m)
                {
                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "absentDeductionPerAbsent must be between 0.01 and 5.00.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Invalid absentDeductionPerAbsent range" } }
                    });
                }

                // ----- Create via repository (role-gated in repo through SMS) -----
                var result = await _repository.AddAsync(dto);

                if (!result.Success)
                {
                    // normalize status
                    if (result.StatusCode == "403") return StatusCode(403, result);
                    if (result.StatusCode == "500") return StatusCode(500, result);
                    return BadRequest(result); // default to 400 for validation/business failures
                }

                // Success
                return CreatedAtAction(nameof(GetById), new { id = result.Data!.Id }, new Result<AttendanceRuleResponseDto>
                {
                    Success = true,
                    Data = result.Data,
                    Message = "Attendance rule created successfully.",
                    StatusCode = "201"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating attendance rule with name '{RuleName}'", dto.RuleName);
                return StatusCode(500, new Result<AttendanceRuleResponseDto>
                {
                    Success = false,
                    Message = "Failed to create attendance rule. Please try again.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = "An unexpected error occurred while processing your request." } }
                });
            }
        }



        [HttpPut("{id}")]
        public async Task<ActionResult<Result<AttendanceRuleResponseDto>>> Update(int id, [FromBody] AttendanceRuleRequestDto dto)
        {
            _logger.LogInformation("Updating attendance rule with ID {AttendanceRuleId}", id);

            try
            {
                var existing = await _repository.GetByIdAsync(id);
                if (existing == null)
                {
                    _logger.LogWarning("Attendance rule with ID {AttendanceRuleId} not found for update", id);
                    return NotFound(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "Attendance rule not found.",
                        StatusCode = "404",
                        Errors = new List<Errors> { new() { ErrorMessage = $"Attendance rule {id} not found" } }
                    });
                }

                if (!ModelState.IsValid)
                {
                    var errors = ModelState
                        .Where(x => x.Value?.Errors.Count > 0)
                        .SelectMany(x => x.Value!.Errors.Select(e => new Errors { ErrorMessage = e.ErrorMessage }))
                        .ToList();

                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "Validation failed",
                        StatusCode = "400",
                        Errors = errors
                    });
                }

                // ----- Time validations (same as Create)
                var totalHours = (dto.FullHours ?? 0) + (dto.HalfHours ?? 0);
                var totalMinutes = (dto.FullMinutes ?? 0) + (dto.HalfMinutes ?? 0);
                var totalTime = TimeSpan.FromHours(totalHours) + TimeSpan.FromMinutes(totalMinutes);

                if (totalTime > TimeSpan.FromHours(24))
                {
                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "Total working duration (Full + Half) cannot exceed 24 hours.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "WorkingHours" } }
                    });
                }

                if (dto.FullHours < 0 || dto.FullMinutes < 0 || dto.HalfHours < 0 || dto.HalfMinutes < 0)
                {
                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "Time values cannot be negative.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "TimeValues" } }
                    });
                }

                if (dto.FullHours == dto.HalfHours && dto.FullMinutes == dto.HalfMinutes)
                {
                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "Full time and Half time cannot be identical.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "TimeValues" } }
                    });
                }

                if ((dto.FullHours ?? 0) == 0 && (dto.FullMinutes ?? 0) == 0 &&
                    (dto.HalfHours ?? 0) == 0 && (dto.HalfMinutes ?? 0) == 0)
                {
                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "All time fields cannot be zero.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "TimeValues" } }
                    });
                }

                // ----- Anomaly validations (match Create)
                if (dto.EnableAnomalyTracking)
                {
                    if (!dto.AnomalyDeductionPerAnomaly.HasValue)
                    {
                        return BadRequest(new Result<AttendanceRuleResponseDto>
                        {
                            Success = false,
                            Message = "anomalyDeductionPerAnomaly is required when enableAnomalyTracking is true.",
                            StatusCode = "400",
                            Errors = new List<Errors> { new() { ErrorMessage = "anomalyDeductionPerAnomaly is required" } }
                        });
                    }
                    if (dto.AnomalyDeductionPerAnomaly < 0.01m || dto.AnomalyDeductionPerAnomaly > 5.00m)
                    {
                        return BadRequest(new Result<AttendanceRuleResponseDto>
                        {
                            Success = false,
                            Message = "anomalyDeductionPerAnomaly must be between 0.01 and 5.00.",
                            StatusCode = "400",
                            Errors = new List<Errors> { new() { ErrorMessage = "Invalid anomalyDeductionPerAnomaly range" } }
                        });
                    }
                }
                else
                {
                    if (dto.AnomalyDeductionPerAnomaly.HasValue)
                    {
                        return BadRequest(new Result<AttendanceRuleResponseDto>
                        {
                            Success = false,
                            Message = "anomalyDeductionPerAnomaly is not allowed when enableAnomalyTracking is false.",
                            StatusCode = "400",
                            Errors = new List<Errors> { new() { ErrorMessage = "anomalyDeductionPerAnomaly disallowed when tracking disabled" } }
                        });
                    }
                }

                // ----- Absent validations (always required, 0.01–2.00)
                if (dto.AbsentDeductionPerAbsent < 0.01m || dto.AbsentDeductionPerAbsent > 5.00m)
                {
                    return BadRequest(new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "absentDeductionPerAbsent must be between 0.01 and 5.00.",
                        StatusCode = "400",
                        Errors = new List<Errors> { new() { ErrorMessage = "Invalid absentDeductionPerAbsent range" } }
                    });
                }

                // ----- Apply changes to entity (includes AbsentDeductionPerAbsent)
                existing.RuleName = dto.RuleName;
                existing.Description = dto.Description;
                existing.InTime = dto.InTime;
                existing.OutTime = dto.OutTime;

                existing.EnableAnomalyTracking = dto.EnableAnomalyTracking;
                existing.AnomalyDeductionPerAnomaly = dto.EnableAnomalyTracking ? dto.AnomalyDeductionPerAnomaly : null;
                existing.AbsentDeductionPerAbsent = dto.EnableAnomalyTracking ? dto.AbsentDeductionPerAbsent : null;

                existing.InGracePeriod = dto.InGracePeriod;
                existing.OutGracePeriod = dto.OutGracePeriod;
                existing.FullHours = dto.FullHours;
                existing.FullMinutes = dto.FullMinutes;
                existing.HalfHours = dto.HalfHours;
                existing.HalfMinutes = dto.HalfMinutes;
                existing.EnableOverTime = dto.EnableOverTime;

                // ----- Save via repository (does SMS role validation + Result<T> wrapper)
                var result = await _repository.UpdateAsync(existing, dto.AdminId, dto.SchoolId);

                if (!result.Success)
                {
                    if (result.StatusCode == "403") return StatusCode(403, result);
                    if (result.StatusCode == "404") return NotFound(result);
                    if (result.StatusCode == "500") return StatusCode(500, result);
                    return BadRequest(result);
                }

                _logger.LogInformation("Successfully updated attendance rule with ID {AttendanceRuleId}", id);
                return Ok(new Result<AttendanceRuleResponseDto>
                {
                    Success = true,
                    Data = result.Data,
                    Message = "Attendance rule updated successfully.",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating attendance rule with ID {AttendanceRuleId}", id);
                return StatusCode(500, new Result<AttendanceRuleResponseDto>
                {
                    Success = false,
                    Message = "Failed to update attendance rule. Please try again.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = "An unexpected error occurred while processing your request." } }
                });
            }
        }


        [HttpDelete("{id}")]
        public async Task<ActionResult<Result<object>>> Delete(int id)
        {
            _logger.LogInformation("Attempting to delete attendance rule with ID {AttendanceRuleId}", id);

            try
            {
                var deleted = await _repository.DeleteAsync(id);

                if (!deleted)
                {
                    _logger.LogWarning("Attendance rule with ID {AttendanceRuleId} not found for deletion", id);
                    return NotFound(new Result<object>
                    {
                        Success = false,
                        Message = "Attendance rule not found.",
                        StatusCode = "404",
                        Errors = new List<Errors> { new() { ErrorMessage = $"Attendance rule {id} not found" } }
                    });
                }

                _logger.LogInformation("Successfully deleted attendance rule with ID {AttendanceRuleId}", id);
                return Ok(new Result<object>
                {
                    Success = true,
                    Message = "Attendance rule deleted successfully.",
                    StatusCode = "200"
                });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Invalid ID provided for attendance rule deletion: {AttendanceRuleId}", id);
                return BadRequest(new Result<object>
                {
                    Success = false,
                    Message = ex.Message,
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Cannot delete attendance rule {AttendanceRuleId} due to business rule violation", id);
                return Conflict(new Result<object>
                {
                    Success = false,
                    Message = ex.Message,
                    StatusCode = "409",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error deleting attendance rule with ID {AttendanceRuleId}", id);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "Failed to delete attendance rule. Please try again.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = "An unexpected error occurred while processing your request." } }
                });
            }
        }

        [HttpGet("assign/{userId}")]
        public async Task<ActionResult<Result<IEnumerable<AssignAttendanceRule>>>> GetAssignedRules(Guid userId)
        {
            _logger.LogInformation("Retrieving assigned attendance rules for user {UserId}", userId);

            try
            {
                var assigned = await _repository.GetAssignedRulesAsync(userId, null);

                if (!assigned.Any())
                {
                    _logger.LogInformation("No attendance rules assigned to user {UserId}", userId);
                    return Ok(new Result<IEnumerable<AssignAttendanceRule>>
                    {
                        Success = true,
                        Data = Array.Empty<AssignAttendanceRule>(),
                        Message = "No attendance rules assigned to this user.",
                        StatusCode = "200"
                    });
                }

                _logger.LogInformation("Found {Count} assigned attendance rules for user {UserId}", assigned.Count(), userId);
                return Ok(new Result<IEnumerable<AssignAttendanceRule>>
                {
                    Success = true,
                    Data = assigned,
                    Message = "Assigned attendance rules retrieved successfully.",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving assigned attendance rules for user {UserId}", userId);
                return StatusCode(500, new Result<IEnumerable<AssignAttendanceRule>>
                {
                    Success = false,
                    Message = "Failed to retrieve assigned attendance rules.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }

        [HttpGet("assign")]
        public async Task<ActionResult<Result<IEnumerable<AssignAttendanceRule>>>> GetAssignedRules([FromQuery] Guid? userId, [FromQuery] int? desigId)
        {
            if (!userId.HasValue && !desigId.HasValue)
            {
                return BadRequest(new Result<IEnumerable<AssignAttendanceRule>>
                {
                    Success = false,
                    Message = "Either userId or designationId must be provided.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Either userId or designationId must be provided." } }
                });
            }

            var assigned = await _repository.GetAssignedRulesAsync(userId, desigId);
            return Ok(new Result<IEnumerable<AssignAttendanceRule>>
            {
                Success = true,
                Data = assigned,
                Message = "Assigned attendance rules retrieved successfully.",
                StatusCode = "200"
            });
        }

        [HttpDelete("assign/{id}")]
        public async Task<ActionResult<Result<object>>> RemoveAssignedRule(int id)
        {
            try
            {
                var removed = await _repository.RemoveAssignedRuleAsync(id);

                if (!removed)
                {
                    _logger.LogWarning("Assigned attendance rule with ID {AssignmentId} not found for removal", id);
                    return NotFound(new Result<object>
                    {
                        Success = false,
                        Message = "Assigned attendance rule not found.",
                        StatusCode = "404",
                        Errors = new List<Errors> { new() { ErrorMessage = $"Assignment {id} not found" } }
                    });
                }

                _logger.LogInformation("Successfully removed attendance rule assignment with ID {AssignmentId}", id);
                return Ok(new Result<object>
                {
                    Success = true,
                    Message = "Attendance rule assignment removed successfully.",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error removing attendance rule assignment with ID {AssignmentId}", id);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "Failed to remove attendance rule assignment. Please try again.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }

        [HttpPost("bulk-assign")]
        public async Task<ActionResult<Result<object>>> BulkAssignRule(
    [FromBody] BulkAssignAttendanceRuleRequestDto request,
    CancellationToken ct)
        {
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            // Repo returns BulkAssignAttendanceRuleResponseDto (NOT Result<...>)
            var dto = await _repository.BulkAssignRuleAsync(request);

            // Decide if this call is overall success or failure
            // - If ALL failed => treat as 400
            // - If at least one success/skip => 200
            var isSuccess = dto.Failed < dto.TotalRequested;
            var statusCode = isSuccess ? 200 : 400;

            var responseResult = new Result<object>
            {
                Success = isSuccess,
                Data = new
                {
                    Message = dto.Message,
                    Details = dto          // full BulkAssignAttendanceRuleResponseDto
                },
                Message = dto.Message,
                StatusCode = statusCode.ToString()
            };

            if (!isSuccess)
                return StatusCode(statusCode, responseResult);

            return Ok(responseResult);
        }


        [HttpPost("bulk-remove-assignments")]
        [ProducesResponseType(typeof(Result<BulkRemoveAssignmentResponseDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Result<object>), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(Result<object>), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(Result<object>), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<Result<BulkRemoveAssignmentResponseDto>>> BulkRemoveAssignments(
            [FromBody] BulkRemoveAssignmentRequestDto request)
        {
            _logger.LogInformation("Received bulk removal request for {Count} assignments, SchoolId: {SchoolId}, AdminId: {AdminId}",
                request.AssignmentIds?.Count ?? 0, request.SchoolId, request.AdminId);

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => new Errors { ErrorMessage = e.ErrorMessage })
                    .ToList();

                return BadRequest(new Result<BulkRemoveAssignmentResponseDto>
                {
                    Success = false,
                    Message = "Invalid request data",
                    StatusCode = "400",
                    Errors = errors
                });
            }

            if (request.SchoolId <= 0)
            {
                return BadRequest(new Result<BulkRemoveAssignmentResponseDto>
                {
                    Success = false,
                    Message = "Valid schoolId is required",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "schoolId must be greater than 0" } }
                });
            }

            if (request.AdminId == Guid.Empty)
            {
                return BadRequest(new Result<BulkRemoveAssignmentResponseDto>
                {
                    Success = false,
                    Message = "Valid adminId is required",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "adminId is required" } }
                });
            }

            if (request.AssignmentIds == null || !request.AssignmentIds.Any())
            {
                return BadRequest(new Result<BulkRemoveAssignmentResponseDto>
                {
                    Success = false,
                    Message = "At least one assignment ID is required",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "AssignmentIds cannot be empty" } }
                });
            }

            try
            {
                var result = await _repository.BulkRemoveAssignmentAsync(request);

                if (result.SuccessfullyRemoved == 0 && result.Failed > 0)
                {
                    return BadRequest(new Result<BulkRemoveAssignmentResponseDto>
                    {
                        Success = false,
                        Data = result,
                        Message = result.Message,
                        StatusCode = "400"
                    });
                }

                var statusCode = result.Failed > 0 ? "206" : "200";

                return Ok(new Result<BulkRemoveAssignmentResponseDto>
                {
                    Success = true,
                    Data = result,
                    Message = result.Message,
                    StatusCode = statusCode
                });
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Unauthorized bulk removal attempt for SchoolId {SchoolId} by AdminId {AdminId}",
                    request.SchoolId, request.AdminId);

                return StatusCode(403, new Result<BulkRemoveAssignmentResponseDto>
                {
                    Success = false,
                    Message = "You do not have permission to remove these assignments",
                    StatusCode = "403",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during bulk removal for SchoolId {SchoolId}", request.SchoolId);

                return StatusCode(500, new Result<BulkRemoveAssignmentResponseDto>
                {
                    Success = false,
                    Message = "An error occurred during bulk removal",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = "An unexpected error occurred. Please try again." } }
                });
            }
        }

        [HttpGet("assignments/existing")]
        public async Task<ActionResult<Result<List<AssignAttendanceRule>>>> GetExistingAssignments(
            [FromQuery] string? userIds = null,
            [FromQuery] string? designationIds = null)
        {
            try
            {
                var userIdList = new List<Guid>();
                var designationIdList = new List<int>();

                if (!string.IsNullOrEmpty(userIds))
                {
                    userIdList = userIds.Split(',')
                        .Where(id => Guid.TryParse(id, out _))
                        .Select(Guid.Parse)
                        .ToList();
                }

                if (!string.IsNullOrEmpty(designationIds))
                {
                    designationIdList = designationIds.Split(',')
                        .Where(id => int.TryParse(id, out _))
                        .Select(int.Parse)
                        .ToList();
                }

                var existingAssignments = await _repository.GetExistingAssignmentsAsync(userIdList, designationIdList);
                return Ok(new Result<List<AssignAttendanceRule>>
                {
                    Success = true,
                    Data = existingAssignments.ToList(),
                    Message = "Existing assignments retrieved successfully.",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new Result<List<AssignAttendanceRule>>
                {
                    Success = false,
                    Message = "An error occurred while fetching existing assignments",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }

        [HttpPost("assign/validate")]
        public async Task<ActionResult<Result<object>>> ValidateAssignment([FromBody] ValidateAssignmentRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => new Errors { ErrorMessage = e.ErrorMessage })
                    .ToList();

                return BadRequest(new Result<object>
                {
                    Success = false,
                    Message = "Validation failed",
                    StatusCode = "400",
                    Errors = errors
                });
            }

            try
            {
                var (canAssign, conflictMessage, existingAssignments) = await _repository.CheckUserAssignmentEligibilityAsync(request.UserId, request.AttendanceRuleId);

                var response = new
                {
                    canAssign = canAssign,
                    message = conflictMessage ?? "User can be assigned the attendance rule",
                    validationDetails = new
                    {
                        userId = request.UserId,
                        attendanceRuleId = request.AttendanceRuleId,
                        hasExistingAssignments = existingAssignments.Any(),
                        existingAssignmentCount = existingAssignments.Count
                    },
                    existingAssignments = existingAssignments.Select(a => new
                    {
                        id = a.Id,
                        attendanceRuleId = a.AttendanceRuleId,
                        ruleName = a.AttendanceRule?.RuleName,
                        effectiveDate = a.EffectiveDate,
                        isCurrentRule = a.AttendanceRuleId == request.AttendanceRuleId
                    }),
                    recommendations = GetAssignmentRecommendations(canAssign, existingAssignments, request.AttendanceRuleId)
                };

                return Ok(new Result<object>
                {
                    Success = true,
                    Data = response,
                    Message = "Assignment validation completed.",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating assignment for user {UserId} and rule {AttendanceRuleId}", request.UserId, request.AttendanceRuleId);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "Error validating assignment eligibility",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }

        private object GetAssignmentRecommendations(bool canAssign, List<AssignAttendanceRule> existingAssignments, int targetRuleId)
        {
            if (canAssign)
            {
                return new
                {
                    action = "PROCEED",
                    message = "Assignment can proceed without conflicts"
                };
            }

            var sameRuleExists = existingAssignments.Any(a => a.AttendanceRuleId == targetRuleId);

            if (sameRuleExists)
            {
                return new
                {
                    action = "DUPLICATE_DETECTED",
                    message = "This rule is already assigned to the user",
                    suggestedActions = new[]
                    {
                        "The assignment is already in place - no action needed",
                        "Check the assignment list to verify current rules"
                    }
                };
            }

            return new
            {
                action = "REPLACE_REQUIRED",
                message = "User has different attendance rule(s) assigned",
                suggestedActions = new[]
                {
                    "Remove existing assignment(s) first, then assign new rule",
                    "Use the replace endpoint to automatically swap rules",
                    "Review existing assignments before proceeding"
                }
            };
        }

        [HttpPost("assign/replace")]
        public async Task<ActionResult<Result<object>>> ReplaceUserRule([FromBody] ReplaceUserRuleRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => new Errors { ErrorMessage = e.ErrorMessage })
                    .ToList();

                return BadRequest(new Result<object>
                {
                    Success = false,
                    Message = "Validation failed",
                    StatusCode = "400",
                    Errors = errors
                });
            }

            try
            {
                var existingAssignments = await _repository.GetAssignedRulesAsync(request.UserId, null);
                var userAssignments = existingAssignments.Where(a => a.UserId == request.UserId).ToList();

                if (!userAssignments.Any())
                {
                    _logger.LogInformation("No existing assignments found for user {UserId}, performing regular assignment instead of replacement", request.UserId);

                    var assignRule = new AssignAttendanceRule
                    {
                        UserId = request.UserId,
                        DesignationId = 0,
                        AttendanceRuleId = request.NewAttendanceRuleId,
                        EffectiveDate = request.EffectiveDate ?? DateTime.UtcNow
                    };

                    var assignResult = await _repository.AssignRuleAsync(assignRule);

                    var data = new
                    {
                        id = assignResult.Id,
                        userId = assignRule.UserId,
                        attendanceRuleId = assignResult.AttendanceRuleId,
                        effectiveDate = assignResult.EffectiveDate
                    };

                    return Ok(new Result<object>
                    {
                        Success = true,
                        Data = new { message = "Attendance rule assigned successfully (no existing rule to replace).", action = "ASSIGNED", data },
                        Message = "Attendance rule assigned.",
                        StatusCode = "200"
                    });
                }

                var sameRuleAssignment = userAssignments.FirstOrDefault(a => a.AttendanceRuleId == request.NewAttendanceRuleId);
                if (sameRuleAssignment != null)
                {
                    _logger.LogWarning("User {UserId} already has attendance rule {AttendanceRuleId} assigned", request.UserId, request.NewAttendanceRuleId);
                    return Conflict(new Result<object>
                    {
                        Success = false,
                        Data = new
                        {
                            message = "User already has this attendance rule assigned.",
                            action = "NO_CHANGE_NEEDED",
                            existingAssignment = new
                            {
                                id = sameRuleAssignment.Id,
                                attendanceRuleId = sameRuleAssignment.AttendanceRuleId,
                                effectiveDate = sameRuleAssignment.EffectiveDate
                            }
                        },
                        Message = "User already assigned this rule.",
                        StatusCode = "409"
                    });
                }

                var result = await _repository.ReplaceUserAttendanceRuleAsync(request.UserId, request.NewAttendanceRuleId, request.EffectiveDate);

                _logger.LogInformation("Successfully replaced attendance rule for user {UserId} with rule {NewAttendanceRuleId}",
                    request.UserId, request.NewAttendanceRuleId);

                return Ok(new Result<object>
                {
                    Success = true,
                    Data = new
                    {
                        message = "Attendance rule replaced successfully.",
                        action = "REPLACED",
                        replacedAssignments = userAssignments.Count,
                        data = new
                        {
                            id = result.Id,
                            userId = result.UserId,
                            attendanceRuleId = result.AttendanceRuleId,
                            effectiveDate = result.EffectiveDate
                        }
                    },
                    Message = "Attendance rule replaced.",
                    StatusCode = "200"
                });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Validation error during rule replacement for user {UserId}", request.UserId);
                return BadRequest(new Result<object>
                {
                    Success = false,
                    Message = ex.Message,
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error replacing attendance rule for user {UserId} with rule {NewAttendanceRuleId}",
                    request.UserId, request.NewAttendanceRuleId);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "Failed to replace attendance rule. Please try again.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }

        [HttpPost("assign")]
        public async Task<ActionResult<Result<object>>> AssignRule([FromBody] AssignAttendanceRuleRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => new Errors { ErrorMessage = e.ErrorMessage })
                    .ToList();

                return BadRequest(new Result<object>
                {
                    Success = false,
                    Message = "Validation failed",
                    StatusCode = "400",
                    Errors = errors
                });
            }

            if (!request.UserId.HasValue && (!request.DesignationId.HasValue || request.DesignationId <= 0))
            {
                return BadRequest(new Result<object>
                {
                    Success = false,
                    Message = "Either UserId or DesignationId must be provided.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Either UserId or DesignationId must be provided." } }
                });
            }

            try
            {
                if (request.UserId.HasValue)
                {
                    var (canAssign, conflictMessage, existingAssignments) = await _repository.CheckUserAssignmentEligibilityAsync(request.UserId.Value, request.AttendanceRuleId);

                    // Check if the same rule is already assigned
                    var sameRuleAssignment = existingAssignments.FirstOrDefault(a => a.AttendanceRuleId == request.AttendanceRuleId);
                    if (sameRuleAssignment != null)
                    {
                        _logger.LogInformation("User {UserId} already has attendance rule {AttendanceRuleId} assigned", request.UserId, request.AttendanceRuleId);
                        return Ok(new Result<object>
                        {
                            Success = true,
                            Message = "This attendance rule is already assigned to the user.",
                            StatusCode = "200",
                            Data = new
                            {
                                id = sameRuleAssignment.Id,
                                userId = sameRuleAssignment.UserId,
                                designationId = sameRuleAssignment.DesignationId,
                                attendanceRuleId = sameRuleAssignment.AttendanceRuleId,
                                effectiveDate = sameRuleAssignment.EffectiveDate,
                                action = "NO_CHANGE_NEEDED"
                            }
                        });
                    }

                    // If there are existing different rules, automatically replace them
                    if (!canAssign && existingAssignments.Any())
                    {
                        _logger.LogInformation("Replacing existing attendance rule(s) for user {UserId} with new rule {AttendanceRuleId}",
                            request.UserId, request.AttendanceRuleId);

                        var result = await _repository.ReplaceUserAttendanceRuleAsync(
                            request.UserId.Value, 
                            request.AttendanceRuleId, 
                            request.EffectiveDate);

                        _logger.LogInformation("Successfully replaced {Count} attendance rule(s) for user {UserId} with rule {AttendanceRuleId}",
                            existingAssignments.Count, request.UserId, request.AttendanceRuleId);

                        return Ok(new Result<object>
                        {
                            Success = true,
                            Data = new
                            {
                                id = result.Id,
                                userId = result.UserId,
                                designationId = result.DesignationId,
                                attendanceRuleId = result.AttendanceRuleId,
                                effectiveDate = result.EffectiveDate,
                                action = "REPLACED",
                                replacedCount = existingAssignments.Count,
                                previousRules = existingAssignments.Select(a => new
                                {
                                    id = a.Id,
                                    attendanceRuleId = a.AttendanceRuleId,
                                    ruleName = a.AttendanceRule?.RuleName
                                }).ToList()
                            },
                            Message = $"Attendance rule assigned successfully. Previous rule(s) have been automatically replaced.",
                            StatusCode = "200"
                        });
                    }
                }

                // No existing rules, proceed with normal assignment
                var assignRule = new AssignAttendanceRule
                {
                    UserId = request.UserId,
                    DesignationId = request.DesignationId ?? 0,
                    AttendanceRuleId = request.AttendanceRuleId,
                    EffectiveDate = request.EffectiveDate ?? DateTime.UtcNow
                };

                var assignResult = await _repository.AssignRuleAsync(assignRule);

                _logger.LogInformation("Successfully assigned attendance rule {AttendanceRuleId} to userId={UserId}, designationId={DesignationId} with assignment ID {AssignmentId}",
                    request.AttendanceRuleId, request.UserId, request.DesignationId, assignResult.Id);

                return Ok(new Result<object>
                {
                    Success = true,
                    Data = new
                    {
                        id = assignResult.Id,
                        userId = assignResult.UserId,
                        designationId = assignResult.DesignationId,
                        attendanceRuleId = assignResult.AttendanceRuleId,
                        effectiveDate = assignResult.EffectiveDate,
                        action = "ASSIGNED"
                    },
                    Message = "Attendance rule assigned successfully.",
                    StatusCode = "200"
                });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Validation error during rule assignment for user {UserId} and rule {AttendanceRuleId}",
                    request.UserId, request.AttendanceRuleId);
                return BadRequest(new Result<object>
                {
                    Success = false,
                    Message = ex.Message,
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Business rule violation during rule assignment for user {UserId} and rule {AttendanceRuleId}",
                    request.UserId, request.AttendanceRuleId);
                return Conflict(new Result<object>
                {
                    Success = false,
                    Message = ex.Message,
                    StatusCode = "409",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error assigning attendance rule {AttendanceRuleId} to user {UserId}",
                    request.AttendanceRuleId, request.UserId);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "Failed to assign attendance rule. Please try again.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }

        [HttpGet("users/school/{schoolId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<Result<List<UserAttendanceRuleListDto>>>> GetAllUsersWithAttendanceRulesAsync([FromRoute] int schoolId, CancellationToken ct)
        {
            _logger.LogInformation("Retrieving all users with attendance rules for SchoolId: {SchoolId}", schoolId);

            if (schoolId <= 0)
            {
                return BadRequest(new Result<List<UserAttendanceRuleListDto>>
                {
                    Success = false,
                    Message = "Valid schoolId is required.",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "schoolId must be greater than 0" } }
                });
            }

            try
            {
                var result = await _assignRuleRepo.GetAllUsersWithAttendanceRulesAsync(schoolId, ct);

                if (!result.Success)
                {
                    return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
                }

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving users with attendance rules for SchoolId: {SchoolId}", schoolId);
                return StatusCode(500, new Result<List<UserAttendanceRuleListDto>>
                {
                    Success = false,
                    Message = "Failed to retrieve users with attendance rules. Please try again.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }
    }
}
