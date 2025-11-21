using System.ComponentModel.DataAnnotations;
using HRMS.Entity.DTO.PunchLogDTO;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/punch-logs")]
    public class PunchLogsController : ControllerBase
    {
        private readonly IPunchLogService _svc;
        private readonly ILogger<PunchLogsController> _logger;

        public PunchLogsController(IPunchLogService svc, ILogger<PunchLogsController> logger)
        {
            _svc = svc;
            _logger = logger;
        }

        // ========= USER endpoints (GET with query params) =========

        /// <summary>
        /// User daily log (single user). GET with query string.
        /// Example: /api/punch-logs/user/daily?userId={GUID}&date=2025-10-26
        /// </summary>
        [HttpGet("user/daily")]
        public async Task<ActionResult<Result<DailyLogDto>>> GetUserDaily(
            [FromQuery, Required] Guid userId,
            [FromQuery, Required] DateTime date)
        {
            using var scope = _logger.BeginScope(new Dictionary<string, object?>
            {
                ["UserId"] = userId,
                ["Date"] = date
            });

            if (!ModelState.IsValid)
            {
                return BadRequest(new Result<DailyLogDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Validation error",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Model validation failed" } }
                });
            }

            try
            {
                // Service returns Result<DailyLogDto>
                var res = await _svc.GetDailyAsync(userId, date);
                return Ok(res);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetUserDaily failed");
                return StatusCode(500, new Result<DailyLogDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching daily log",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }

        /// <summary>
        /// User monthly log (single user). GET with query string.
        /// Example: /api/punch-logs/user/monthly?userId={GUID}&year=2025&month=10&page=1&pageSize=50
        /// </summary>
        [HttpGet("user/monthly")]
        public async Task<ActionResult<Result<MonthlyLogResponseDto>>> GetUserMonthly(
            [FromQuery, Required] Guid userId,
            [FromQuery, Required, Range(2000, 3000)] int year,
            [FromQuery, Required, Range(1, 12)] int month,
            [FromQuery] int? page,
            [FromQuery] int? pageSize)
        {
            using var scope = _logger.BeginScope(new Dictionary<string, object?>
            {
                ["UserId"] = userId,
                ["Year"] = year,
                ["Month"] = month,
                ["Page"] = page,
                ["PageSize"] = pageSize
            });

            if (!ModelState.IsValid)
            {
                return BadRequest(new Result<MonthlyLogResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Validation error",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Model validation failed" } }
                });
            }

            try
            {
                var res = await _svc.GetMonthlyAsync(userId, year, month, page, pageSize);
                return Ok(res);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetUserMonthly failed");
                return StatusCode(500, new Result<MonthlyLogResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching monthly logs",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }

        // ========= ADMIN endpoints (GET with query params) =========

        /// <summary>
        /// Admin daily logs for a school + date (optionally for a single user).
        /// NOTE: Current service signature provides GetDailyAllAsync(DateTime).
        /// Example: /api/punch-logs/admin/daily?adminId={GUID}&schoolId=1&date=2025-10-26&userId={GUID?}
        /// </summary>
        [HttpGet("admin/daily")]
        public async Task<ActionResult<Result<DailyLogResponseDto>>> GetAdminDaily(
            [FromQuery, Required] int schoolId,
            [FromQuery, Required] DateTime date)
        {
            using var scope = _logger.BeginScope(new Dictionary<string, object?>
            {
                ["SchoolId"] = schoolId,
                ["Date"] = date
            });

            if (!ModelState.IsValid)
            {
                return BadRequest(new Result<DailyLogResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Validation error",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Model validation failed" } }
                });
            }

            try
            {
                // If you extend the service to accept schoolId/userId, update this call.
                var res = await _svc.GetDailyAllAsync(date);
                return Ok(res);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetAdminDaily failed");
                return StatusCode(500, new Result<DailyLogResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching daily logs",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }

        /// <summary>
        /// Admin monthly logs for a school + year/month (optionally for a single user).
        /// Example: /api/punch-logs/admin/monthly?adminId={GUID}&schoolId=1&year=2025&month=10&userId={GUID?}&page=1&pageSize=50
        /// </summary>
        [HttpGet("admin/monthly")]
        public async Task<ActionResult<Result<MonthlyLogResponseDto>>> GetAdminMonthly(
            [FromQuery, Required] int schoolId,
            [FromQuery, Required, Range(2000, 3000)] int year,
            [FromQuery, Required, Range(1, 12)] int month,
            [FromQuery] int? page,
            [FromQuery] int? pageSize)
        {
            using var scope = _logger.BeginScope(new Dictionary<string, object?>
            {
                ["SchoolId"] = schoolId,
                ["Year"] = year,
                ["Month"] = month,
                ["Page"] = page,
                ["PageSize"] = pageSize
            });

            if (!ModelState.IsValid)
            {
                return BadRequest(new Result<MonthlyLogResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Validation error",
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = "Model validation failed" } }
                });
            }

            try
            {
                var res = await _svc.GetMonthlyAllAsync(year, month, page, pageSize, schoolId);
                return Ok(res);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetAdminMonthly failed");
                return StatusCode(500, new Result<MonthlyLogResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching monthly logs",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                });
            }
        }
        [HttpGet("admin/monthly/export")]
        public async Task<IActionResult> ExportAdminMonthlyCsv(
     [FromQuery, Required, Range(2000, 3000)] int year,
     [FromQuery, Required, Range(1, 12)] int month,
     [FromQuery] int? schoolId,
     CancellationToken ct)
        {
            using var scope = _logger.BeginScope(new Dictionary<string, object?>
            {
                ["SchoolId"] = schoolId,
                ["Year"] = year,
                ["Month"] = month
            });

            if (!ModelState.IsValid)
                return BadRequest("Validation error");

            try
            {
                // Do NOT deconstruct -> use Item1/Item2/Item3 for max compatibility
                var result = await _svc.ExportMonthlyAllAsync(year, month, schoolId, ct);

                var bytes = result.Item1;          // byte[]
                var contentType = result.Item2;    // string
                var fileName = result.Item3;       // string

                return File(bytes, contentType, fileName);
            }
            catch (ArgumentException aex)
            {
                _logger.LogWarning(aex, "ExportAdminMonthlyCsv bad input");
                return BadRequest(aex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ExportAdminMonthlyCsv failed");
                return StatusCode(StatusCodes.Status500InternalServerError, "Error exporting monthly logs");
            }
        }
         /// <summary>
        /// List attendance requests that were processed (approved or penalty reverted), excluding rejected.
        /// Optional filters: userId, schoolId, date range, pagination.
        /// </summary>
        [HttpGet("requested-and-approved")]
        public async Task<IActionResult> GetRequestedAndApproved(
            [FromQuery] Guid userId,
            [FromQuery, Required] int? schoolId,
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            CancellationToken ct)
        {
            // Optional sanity check for date range
            if (startDate.HasValue && endDate.HasValue && startDate > endDate)
                return BadRequest(new { message = "startDate must be <= endDate" });

            var result = await _svc.GetRequestedAndApprovedAsync(userId, schoolId, startDate, endDate, page, pageSize);
            var code = int.TryParse(result.StatusCode ?? "200", out var sc) ? sc : 200;
            return StatusCode(code, result);
        }

        /// <summary>
        /// List attendance requests that are still pending (requested but not approved/reverted), excluding rejected.
        /// Optional filters: userId, schoolId, date range, pagination.
        /// </summary>
        [HttpGet("requested")]
        public async Task<IActionResult> GetRequested(
            [FromQuery] Guid? userId,
            [FromQuery, Required] int? schoolId,
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate,
            [FromQuery] int? page,
            [FromQuery] int? pageSize,
            CancellationToken ct)
        {
            if (startDate.HasValue && endDate.HasValue && startDate > endDate)
                return BadRequest(new { message = "startDate must be <= endDate" });

            var result = await _svc.GetRequestedAsync(userId, schoolId, startDate, endDate, page, pageSize);
            var code = int.TryParse(result.StatusCode ?? "200", out var sc) ? sc : 200;
            return StatusCode(code, result);
        }
    }
}

