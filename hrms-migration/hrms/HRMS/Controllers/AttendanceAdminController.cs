using Microsoft.AspNetCore.Mvc;
using SMSystem.Services.Interfaces;
using SMSystem.Services.Repository;

namespace HRMS.Controllers
{
    public sealed record BackfillAbsencesRequest
    {
        public DateTime ForDateLocal { get; init; }           // e.g. "2025-10-27"
        public bool SkipOffAndHolidaysAndFullLeave { get; init; } = true;
    }

    [ApiController]
    [Route("admin/attendance")]
    public class AttendanceAdminController : ControllerBase
    {
        private readonly IPunchService _punchService;
        public AttendanceAdminController(IPunchService punchService)
        {
            _punchService = punchService;
        }
        
        // POST admin/attendance/mark-absent-on
        [HttpPost("mark-absent-on")]
        public async Task<IActionResult> MarkAbsentOn([FromBody] BackfillAbsencesRequest req, CancellationToken ct)
        {
            if (req == null) return BadRequest(new { success = false, message = "Invalid request" });

            var res = await _punchService.MarkAbsencesForDateAsync(
                req.ForDateLocal,
                req.SkipOffAndHolidaysAndFullLeave,
                ct);

            return Ok(new
            {
                success = true,
                date = res.ForDateLocal.ToString("yyyy-MM-dd"),
                res.TotalEligibleUsers,
                res.AlreadyHadPunch,
                res.MarkedAbsent,
                res.SkippedByCalendarOrLeave
            });
        }

        // Convenience: POST admin/attendance/mark-absent-yesterday
        [HttpPost("mark-absent-yesterday")]
        public async Task<IActionResult> MarkAbsentYesterday(CancellationToken ct)
        {
            var ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
            var forDate = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ist).Date.AddDays(-1);
            var res = await _punchService.MarkAbsencesForDateAsync(forDate, true, ct);
            return Ok(new
            {
                success = true,
                date = res.ForDateLocal.ToString("yyyy-MM-dd"),
                res.TotalEligibleUsers,
                res.AlreadyHadPunch,
                res.MarkedAbsent,
                res.SkippedByCalendarOrLeave
            });
        }
    }
}
