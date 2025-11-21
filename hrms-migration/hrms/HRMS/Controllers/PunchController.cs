using HRMS.Entity.DTO.PunchDTO;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SMSystem.Entity.ModelDTO.PunchDTO;
using SMSystem.Services.Interfaces;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SMSystem.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PunchController : ControllerBase
    {
        private readonly IPunchService _punchService;
        private readonly ILogger<PunchController> _logger;

        public PunchController(IPunchService punchService, ILogger<PunchController> logger)
        {
            _punchService = punchService;
            _logger = logger;
        }

        [HttpPost("geo/clock-in")]
        public async Task<IActionResult> GeoClockIn([FromBody] GeoPunchRequestDto dto, CancellationToken ct)
        {
            try
            {
                var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";
                var result = await _punchService.GeoClockInAsync(dto, ip, ct);
                
                return Ok(new Result<object>
                {
                    Success = true,
                    Data = result,
                    Message = "Geo clock-in successful",
                    StatusCode = "200"
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new Result<object>
                {
                    Success = false,
                    Message = ex.Message,
                    StatusCode = "400",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 400 } }
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new Result<object>
                {
                    Success = false,
                    Message = ex.Message,
                    StatusCode = "400",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 400 } }
                });
            }
        }

        [HttpPut("geo/clock-out")]
        public async Task<IActionResult> GeoClockOut([FromBody] GeoPunchRequestDto dto, CancellationToken ct)
        {
            try
            {
                var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";
                var res = await _punchService.GeoClockOutAsync(dto, ip, ct);
                
                return Ok(new Result<object>
                {
                    Success = true,
                    Data = res,
                    Message = "Geo clock-out successful",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during geo clock-out");
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "An error occurred during geo clock-out",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
                });
            }
        }

        [HttpPost("geo/second-clock-in")]
        public async Task<IActionResult> GeoSecondClockIn([FromBody] GeoPunchRequestDto dto, CancellationToken ct)
        {
            try
            {
                var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";
                var res = await _punchService.GeoSecondClockInAsync(dto, ip, ct);
                
                return Ok(new Result<object>
                {
                    Success = true,
                    Data = res,
                    Message = "Geo second clock-in successful",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during geo second clock-in");
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "An error occurred during geo second clock-in",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
                });
            }
        }

        [HttpPut("geo/second-clock-out")]
        public async Task<IActionResult> GeoSecondClockOut([FromBody] GeoPunchRequestDto dto, CancellationToken ct)
        {
            try
            {
                var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";
                var res = await _punchService.GeoSecondClockOutAsync(dto, ip, ct);
                
                return Ok(new Result<object>
                {
                    Success = true,
                    Data = res,
                    Message = "Geo second clock-out successful",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during geo second clock-out");
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "An error occurred during geo second clock-out",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
                });
            }
        }

        [HttpGet("{userId:Guid}")]
        public async Task<IActionResult> GetAll([FromRoute] Guid userId, CancellationToken cancellationToken)
        {
            try
            {
                var punches = await _punchService.GetAllAsync(userId, cancellationToken);
                
                return Ok(new Result<object>
                {
                    Success = true,
                    Data = punches,
                    Message = "Punches retrieved successfully",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving punches for user {UserId}", userId);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "An error occurred while retrieving punch records",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
                });
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var punch = await _punchService.GetByIdAsync(id);
                if (punch == null)
                {
                    return NotFound(new Result<object>
                    {
                        Success = false,
                        Message = "Punch record not found",
                        StatusCode = "404",
                        Errors = new List<Errors> { new Errors { ErrorMessage = $"Punch with ID {id} not found", ErrorCode = 404 } }
                    });
                }

                return Ok(new Result<object>
                {
                    Success = true,
                    Data = punch,
                    Message = "Punch retrieved successfully",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving punch {PunchId}", id);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "An error occurred while retrieving the punch record",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
                });
            }
        }

        //[HttpGet("user/{userId:guid}/month")]
        //public async Task<ActionResult<Result<MonthlyPunchReportDto>>> GetUserMonth(Guid userId, [FromQuery] int? year, [FromQuery] int? month, CancellationToken ct)
        //{
        //    try
        //    {
        //        var report = await _punchService.GetAllByUserForMonthAsync(userId, year, month, ct);

        //        return Ok(new Result<MonthlyPunchReportDto>
        //        {
        //            Success = true,
        //            Data = report,
        //            Message = "Monthly punch report retrieved successfully",
        //            StatusCode = "200"
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, "Error retrieving monthly report for user {UserId}", userId);
        //        return StatusCode(500, new Result<MonthlyPunchReportDto>
        //        {
        //            Success = false,
        //            Message = "An error occurred while retrieving the monthly punch report",
        //            StatusCode = "500",
        //            Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
        //        });
        //    }
        //}

        //[HttpPost]
        //public async Task<IActionResult> Create([FromBody] CreatePunchDTO dto)
        //{
        //    // Validate model state first
        //    if (!ModelState.IsValid)
        //    {
        //        return BadRequest(new Result<object>
        //        {
        //            Success = false,
        //            Message = "Validation failed",
        //            StatusCode = "400",
        //            Errors = ModelState.SelectMany(x => x.Value.Errors)
        //                .Select((e, i) => new Errors { Id = i, ErrorMessage = e.ErrorMessage, ErrorCode = 400 })
        //                .ToList()
        //        });
        //    }

        //    // Additional server-side validation
        //    var validationErrors = ValidateClockInTime(dto);
        //    if (validationErrors.Any())
        //    {
        //        return BadRequest(new Result<object>
        //        {
        //            Success = false,
        //            Message = "Validation failed",
        //            StatusCode = "400",
        //            Errors = validationErrors.Select((e, i) => new Errors 
        //            { 
        //                Id = i, 
        //                ErrorKey = e.Key, 
        //                ErrorMessage = e.Value, 
        //                ErrorCode = 400 
        //            }).ToList()
        //        });
        //    }

        //    try
        //    {
        //        // Automatically capture client IP address
        //        var clientIpAddress = IpAddressHelper.GetClientIpAddress(HttpContext);

        //        var punch = await _punchService.CreateAsync(dto, clientIpAddress);
        //        _logger.LogInformation("Punch created successfully with ID {PunchId} for user {UserId}", punch.Id, dto.UserId);

        //        return CreatedAtAction(nameof(GetById), new { id = punch.Id }, new Result<object>
        //        {
        //            Success = true,
        //            Data = punch,
        //            Message = "Punch record created successfully",
        //            StatusCode = "201"
        //        });
        //    }
        //    catch (InvalidOperationException ex)
        //    {
        //        _logger.LogWarning("Punch creation failed due to business rule violation: {Error}", ex.Message);
        //        return Conflict(new Result<object>
        //        {
        //            Success = false,
        //            Message = "Business rule violation",
        //            StatusCode = "409",
        //            Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 409 } }
        //        });
        //    }
        //    catch (ArgumentException ex)
        //    {
        //        _logger.LogWarning("Punch creation failed due to invalid user: {Error}", ex.Message);
        //        return BadRequest(new Result<object>
        //        {
        //            Success = false,
        //            Message = "Invalid user information",
        //            StatusCode = "400",
        //            Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 400 } }
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, "Unexpected error creating punch for user {UserId}", dto.UserId);
        //        return StatusCode(500, new Result<object>
        //        {
        //            Success = false,
        //            Message = "An unexpected error occurred while creating the punch record",
        //            StatusCode = "500",
        //            Errors = new List<Errors> { new Errors { ErrorMessage = "Internal server error. Please try again later or contact support.", ErrorCode = 500 } }
        //        });
        //    }
        //}

        //[HttpPut("{id}")]
        //public async Task<IActionResult> Update(int id, [FromBody] PunchRequestDto dto)
        //{
        //    if (!ModelState.IsValid)
        //    {
        //        return BadRequest(new Result<object>
        //        {
        //            Success = false,
        //            Message = "Validation failed",
        //            StatusCode = "400",
        //            Errors = ModelState.SelectMany(x => x.Value.Errors)
        //                .Select((e, i) => new Errors { Id = i, ErrorMessage = e.ErrorMessage, ErrorCode = 400 })
        //                .ToList()
        //        });
        //    }

        //    // Additional server-side validation for update
        //    var validationErrors = ValidatePunchTimes(dto);
        //    if (validationErrors.Any())
        //    {
        //        return BadRequest(new Result<object>
        //        {
        //            Success = false,
        //            Message = "Validation failed",
        //            StatusCode = "400",
        //            Errors = validationErrors.Select((e, i) => new Errors 
        //            { 
        //                Id = i, 
        //                ErrorKey = e.Key, 
        //                ErrorMessage = e.Value, 
        //                ErrorCode = 400 
        //            }).ToList()
        //        });
        //    }

        //    try
        //    {
        //        // Automatically capture client IP address
        //        var clientIpAddress = IpAddressHelper.GetClientIpAddress(HttpContext);

        //        var punch = await _punchService.UpdateAsync(id, dto, clientIpAddress);
        //        if (punch == null)
        //        {
        //            return NotFound(new Result<object>
        //            {
        //                Success = false,
        //                Message = "Punch record not found",
        //                StatusCode = "404",
        //                Errors = new List<Errors> { new Errors { ErrorMessage = $"Punch with ID {id} not found", ErrorCode = 404 } }
        //            });
        //        }

        //        _logger.LogInformation("Punch updated successfully with ID {PunchId} for user {UserId}", id, dto.UserId);

        //        return Ok(new Result<object>
        //        {
        //            Success = true,
        //            Data = punch,
        //            Message = "Punch record updated successfully",
        //            StatusCode = "200"
        //        });
        //    }
        //    catch (ArgumentException ex)
        //    {
        //        _logger.LogWarning("Punch update failed due to invalid user: {Error}", ex.Message);
        //        return BadRequest(new Result<object>
        //        {
        //            Success = false,
        //            Message = "Invalid user information",
        //            StatusCode = "400",
        //            Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 400 } }
        //        });
        //    }
        //    catch (UnauthorizedAccessException ex)
        //    {
        //        _logger.LogWarning("Punch update failed due to authorization error: {Error}", ex.Message);
        //        return StatusCode(403, new Result<object>
        //        {
        //            Success = false,
        //            Message = "Access denied",
        //            StatusCode = "403",
        //            Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 403 } }
        //        });
        //    }
        //    catch (InvalidOperationException ex)
        //    {
        //        _logger.LogWarning("Punch update failed due to business rule violation: {Error}", ex.Message);
        //        return Conflict(new Result<object>
        //        {
        //            Success = false,
        //            Message = "Business rule violation",
        //            StatusCode = "409",
        //            Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 409 } }
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, "Unexpected error updating punch {PunchId} for user {UserId}", id, dto.UserId);
        //        return StatusCode(500, new Result<object>
        //        {
        //            Success = false,
        //            Message = "An unexpected error occurred while updating the punch record",
        //            StatusCode = "500",
        //            Errors = new List<Errors> { new Errors { ErrorMessage = "Internal server error. Please try again later or contact support.", ErrorCode = 500 } }
        //        });
        //    }
        //}

        //[HttpPut("revert-compoff/{punchId:int}")]
        //public async Task<IActionResult> RevertCompOff(int punchId)
        //{
        //    try
        //    {
        //        var success = await _punchService.RevertCompOffAsync(punchId);
        //        if (!success)
        //        {
        //            return NotFound(new Result<object>
        //            {
        //                Success = false,
        //                Message = "Punch record not found",
        //                StatusCode = "404",
        //                Errors = new List<Errors> { new Errors { ErrorMessage = $"Punch with ID {punchId} not found", ErrorCode = 404 } }
        //            });
        //        }

        //        return Ok(new Result<object>
        //        {
        //            Success = true,
        //            Message = "CompOff reverted successfully",
        //            StatusCode = "200"
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, "Error reverting CompOff for punch {PunchId}", punchId);
        //        return StatusCode(500, new Result<object>
        //        {
        //            Success = false,
        //            Message = "An error occurred while reverting CompOff",
        //            StatusCode = "500",
        //            Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
        //        });
        //    }
        //}


        [HttpPut("mark-requested/{punchId:int}")]
        public async Task<IActionResult> MarkRequested(int punchId)
        {
            try
            {
                var success = await _punchService.MarkRequestedAsync(punchId);
                if (!success)
                {
                    return NotFound(new Result<object>
                    {
                        Success = false,
                        Message = "Punch record not found",
                        StatusCode = "404",
                        Errors = new List<Errors> { new Errors { ErrorMessage = $"Punch with ID {punchId} not found", ErrorCode = 404 } }
                    });
                }

                return Ok(new Result<object>
                {
                    Success = true,
                    Message = "Punch request marked successfully",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marking punch as requested {PunchId}", punchId);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "An error occurred while marking punch request",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
                });
            }
        }


        [HttpPut("revert-Penaltyoff/{punchId:int}")]
        public async Task<IActionResult> RevertPenaltyOff(int punchId)
        {
            try
            {
                var success = await _punchService.RevertPenaltyRevertedAsync(punchId);
                if (!success)
                {
                    return NotFound(new Result<object>
                    {
                        Success = false,
                        Message = "Punch record not found",
                        StatusCode = "404",
                        Errors = new List<Errors> { new Errors { ErrorMessage = $"Punch with ID {punchId} not found", ErrorCode = 404 } }
                    });
                }

                return Ok(new Result<object>
                {
                    Success = true,
                    Message = "Penalty reverted successfully",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reverting penalty for punch {PunchId}", punchId);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "An error occurred while reverting penalty",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
                });
            }
        }

        [HttpPut("Approve-request/{punchId:int}")]
        public async Task<IActionResult> ApproveRequest(int punchId)
        {
            try
            {
                var success = await _punchService.ApprovedAsync(punchId);
                if (!success)
                {
                    return NotFound(new Result<object>
                    {
                        Success = false,
                        Message = "Punch record not found",
                        StatusCode = "404",
                        Errors = new List<Errors> { new Errors { ErrorMessage = $"Punch with ID {punchId} not found", ErrorCode = 404 } }
                    });
                }

                return Ok(new Result<object>
                {
                    Success = true,
                    Message = "Punch request approved successfully",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error approving punch request {PunchId}", punchId);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "An error occurred while approving punch request",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
                });
            }
        }

        [HttpPut("Reject-request/{punchId:int}")]
        public async Task<IActionResult> RejectRequest(int punchId)
        {
            try
            {
                var success = await _punchService.RejectedAsync(punchId);
                if (!success)
                {
                    return NotFound(new Result<object>
                    {
                        Success = false,
                        Message = "Punch record not found",
                        StatusCode = "404",
                        Errors = new List<Errors> { new Errors { ErrorMessage = $"Punch with ID {punchId} not found", ErrorCode = 404 } }
                    });
                }

                return Ok(new Result<object>
                {
                    Success = true,
                    Message = "Punch request rejected successfully",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error rejecting punch request {PunchId}", punchId);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "An error occurred while rejecting punch request",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
                });
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var result = await _punchService.DeleteAsync(id);
                if (!result) 
                {
                    return NotFound(new Result<object>
                    {
                        Success = false,
                        Message = "Punch record not found",
                        StatusCode = "404",
                        Errors = new List<Errors> { new Errors { ErrorMessage = $"Punch with ID {id} not found", ErrorCode = 404 } }
                    });
                }
                
                return Ok(new Result<object>
                {
                    Success = true,
                    Message = "Punch record deleted successfully",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting punch {PunchId}", id);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "An error occurred while deleting the punch record",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
                });
            }
        }

        [HttpGet("debug/ip-info")]
        public IActionResult GetIpInfo()
        {
            try
            {
                var ipInfo = IpAddressHelper.GetDetailedIpInfo(HttpContext);
                return Ok(new Result<object>
                {
                    Success = true,
                    Data = ipInfo,
                    Message = "IP information retrieved successfully",
                    StatusCode = "200"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving IP information");
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "An error occurred while retrieving IP information",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message, ErrorCode = 500 } }
                });
            }
        }

        // Private validation methods
        //private Dictionary<string, string> ValidateClockInTime(CreatePunchDTO dto)
        //{
        //    var errors = new Dictionary<string, string>();
        //    var now = DateTime.UtcNow;

        //    if (dto.FirstClockInTime.HasValue)
        //    {
        //        var clockInTime = dto.FirstClockInTime.Value;
                
        //        // Define business rules for acceptable clock-in times
        //        var minAllowedTime = now.AddDays(-1);   // No more than 1 days in the past
        //        var maxAllowedTime = now.AddMinutes(1); // No more than 1 minute in the future
                
        //        // Check if clock-in time is on a weekend (optional business rule)
        //        if (clockInTime.DayOfWeek == DayOfWeek.Saturday || clockInTime.DayOfWeek == DayOfWeek.Sunday)
        //        {
        //            // This could be a warning or error depending on business rules
        //            // errors.Add("FirstClockInTime", "Clock-in time is on a weekend. Please verify this is correct.");
        //        }

        //        // Check if clock-in time is during reasonable hours (optional)
        //        var timeOfDay = clockInTime.TimeOfDay;
        //        if (timeOfDay < TimeSpan.FromHours(4) || timeOfDay > TimeSpan.FromHours(23))
        //        {
        //            errors.Add("FirstClockInTime", "Clock-in time appears to be outside normal working hours. Please verify this is correct.");
        //        }
        //    }

        //    return errors;
        //}

        //private Dictionary<string, string> ValidatePunchTimes(PunchRequestDto dto)
        //{
        //    var errors = new Dictionary<string, string>();
        //    var now = DateTime.UtcNow;
        //    var minAllowedTime = now.AddDays(-1);  // allow up to 1 days past
        //    var maxAllowedTime = now.AddDays(1);   // allow up to 1 days future

        //    // --- Helper method to check range ---
        //    void ValidateTimeRange(DateTime? time, string fieldName)
        //    {
        //        if (time.HasValue && (time.Value < minAllowedTime || time.Value > maxAllowedTime))
        //        {
        //            errors.Add(fieldName, $"{fieldName} must be within ±1 days of the current date.");
        //        }
        //    }

        //    // --- Validate all timestamp fields for realistic range ---
        //    ValidateTimeRange(dto.FirstClockInTime, nameof(dto.FirstClockInTime));
        //    ValidateTimeRange(dto.FirstClockOutTime, nameof(dto.FirstClockOutTime));
        //    ValidateTimeRange(dto.SecondClockInTime, nameof(dto.SecondClockInTime));
        //    ValidateTimeRange(dto.SecondClockOutTime, nameof(dto.SecondClockOutTime));

        //    // --- Validate logical ordering ---
        //    if (dto.FirstClockInTime.HasValue && dto.FirstClockOutTime.HasValue)
        //    {
        //        if (dto.FirstClockOutTime.Value <= dto.FirstClockInTime.Value)
        //        {
        //            errors.Add("FirstClockOutTime", "First clock-out time must be after first clock-in time");
        //        }
        //    }

        //    if (dto.FirstClockOutTime.HasValue && dto.SecondClockInTime.HasValue)
        //    {
        //        if (dto.SecondClockInTime.Value <= dto.FirstClockOutTime.Value)
        //        {
        //            errors.Add("SecondClockInTime", "Second clock-in time must be after first clock-out time");
        //        }
        //    }

        //    if (dto.SecondClockInTime.HasValue && dto.SecondClockOutTime.HasValue)
        //    {
        //        if (dto.SecondClockOutTime.Value <= dto.SecondClockInTime.Value)
        //        {
        //            errors.Add("SecondClockOutTime", "Second clock-out time must be after second clock-in time");
        //        }
        //    }

        //    // --- NEW VALIDATION: all timestamps being equal ---
        //    var providedTimes = new List<DateTime?> { dto.FirstClockOutTime, dto.SecondClockInTime, dto.SecondClockOutTime }
        //        .Where(t => t.HasValue)
        //        .Select(t => t.Value)
        //        .ToList();

        //    if (providedTimes.Count > 1 && providedTimes.All(t => t == providedTimes.First()))
        //    {
        //        errors.Add("Timestamps", "Clock-out and subsequent clock-in/out times cannot all be the same.");
        //    }

        //    return errors;
        //}
    }
}
