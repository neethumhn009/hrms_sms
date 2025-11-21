using HRMS.Entity.DTO.AttendanceDTO;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AttendanceController : ControllerBase
    {
        private readonly IPayrollAttendanceService _attendanceService;

        public AttendanceController(IPayrollAttendanceService attendanceService)
        {
            _attendanceService = attendanceService;
        }

        // GET all attendance by SchoolId
        [HttpGet("school/{schoolId:int}/{year:int}/{month:int}")]
        public async Task<IActionResult> GetBySchool(int schoolId, int year, int month)
        {
            var result = await _attendanceService.GetMonthlyAttendanceBySchoolAsync(schoolId, year, month);
            return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
        }

        // UPDATE attendance (LOP/WFO)
        //[HttpPut]
        //public async Task<ActionResult<Result<AttendanceSummaryDto>>> UpdateAsync([FromQuery] int year, [FromQuery] int month, [FromBody] UpdateAttendanceDto dto)
        //{
        //    var result = await _attendanceService.UpdateAsync(dto, year, month);

        //    if (!result.Success)
        //        return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

        //    return Ok(result);
        //}

    }
}
