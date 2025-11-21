// Controllers/PayRegistersController.cs
using HRMS.Entity.DTO.PayRegisterDTO;
using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using HRMS.Services.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PayRegistersController : ControllerBase
    {
        private readonly IPayRegisterService _svc;
        private readonly ILogger<PayRegistersController> _logger;
       
       

        public PayRegistersController( IPayRegisterService svc, ILogger<PayRegistersController> logger)
        {
            _svc = svc; _logger = logger;
        }

        [HttpGet("school/{schoolId:int}/{year:int}/{month:int}")]
        public async Task<IActionResult> GetBySchool(int schoolId, int year, int month)
        {
            var result = await _svc.GetBySchoolAsync(schoolId, year, month);
            return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
        }

        [HttpGet("user/{userId:guid}/{year:int}/{month:int}")]
        public async Task<IActionResult> GetByUser(Guid userId, int year, int month)
        {
            var result = await _svc.GetByUserAsync(userId, year, month);
            return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
        }

        public record IdsRequest(IEnumerable<int> PayRegisterIds);

        [HttpPost("calculate/{schoolId:int}/{year:int}/{month:int}")]
        public async Task<IActionResult> Calculate(int schoolId, int year, int month, [FromBody] IdsRequest req)
        {
            await _svc.CalculateByIdsAsync(schoolId, year, month, req?.PayRegisterIds ?? Array.Empty<int>());
            // return the refreshed table in one call
            var refreshed = await _svc.GetBySchoolAsync(schoolId, year, month);
            return Ok(refreshed);
        }

        [HttpPost("revert/{schoolId:int}/{year:int}/{month:int}")]
        public async Task<IActionResult> Revert(int schoolId, int year, int month, [FromBody] IdsRequest req)
        {
            await _svc.RevertByIdsAsync(schoolId, year, month, req?.PayRegisterIds ?? Array.Empty<int>());
            var refreshed = await _svc.GetBySchoolAsync(schoolId, year, month);
            return Ok(refreshed);
        }
        public record PayRegisterIdsRequest(IEnumerable<int> PayRegisterIds);

        [HttpPost("run-payroll/{schoolId:int}/{year:int}/{month:int}")]
        public async Task<IActionResult> RunPayroll(
            int schoolId, int year, int month, [FromBody] PayRegisterIdsRequest req)
        {
            var (updated, skipped) = await _svc.RunPayrollByIdsAsync(
                schoolId, year, month, req?.PayRegisterIds ?? Array.Empty<int>());

            // return refreshed table so UI reflects the latest
            var table = await _svc.GetBySchoolAsync(schoolId, year, month);
            table.Message = $"Run Payroll: updated={updated}, skipped={skipped}";
            return StatusCode(int.Parse(table.StatusCode ?? "200"), table);
        }

        [HttpPost("generate-payslip/{schoolId:int}/{year:int}/{month:int}")]
        public async Task<IActionResult> GeneratePayslip(
            int schoolId, int year, int month, [FromBody] PayRegisterIdsRequest req)
        {
            var (updated, skipped) = await _svc.GeneratePayslipByIdsAsync(
                schoolId, year, month, req?.PayRegisterIds ?? Array.Empty<int>());

            var table = await _svc.GetBySchoolAsync(schoolId, year, month);
            table.Message = $"Generate Payslip: updated={updated}, skipped={skipped}";
            return StatusCode(int.Parse(table.StatusCode ?? "200"), table);
        }


      
        public record PayoutStatusRequest(IEnumerable<int> PayRegisterIds, string PayoutStatus);

        // POST: api/PayRegisters/payout-status/{schoolId}/{year}/{month}
        [HttpPost("payout-status/{schoolId:int}/{year:int}/{month:int}")]
        public async Task<IActionResult> SetPayoutStatus(
            int schoolId, int year, int month,
            [FromBody] PayoutStatusRequest req)
        {
            await _svc.SetPayoutStatusByIdsAsync(schoolId, year, month, req.PayRegisterIds, req.PayoutStatus);
            var table = await _svc.GetBySchoolAsync(schoolId, year, month);
            return Ok(table);
        }


        [HttpGet("download")]
        [Produces("application/pdf", "application/json")]
        public async Task<IActionResult> Download([FromQuery] Guid userId, [FromQuery] int schoolId, [FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        {
            if (userId == Guid.Empty)
                return BadRequest(new { message = "userId is required." });

            if (schoolId <= 0)
                return BadRequest(new { message = "schoolId is required and must be > 0." });

            if (year < 2025 || year > 2050)
                return BadRequest(new { message = "year must be between 2025 and 2050." });

            if (month < 1 || month > 12)
                return BadRequest(new { message = "month must be between 1 and 12." });

            _logger.LogInformation("Payslip download requested: user={UserId}, school={SchoolId}, ym={Year}-{Month}",
                userId, schoolId, year, month);

            // First, get the employee details to format the filename
            var employeeDetails = await _svc.GetByUserAsync(userId, year, month);
            
            // Generate the PDF
            var res = await _svc.GeneratePayslipAsync(userId, schoolId, year, month, ct);

            if (!res.Success || res.Data is null || res.Data.Length == 0)
                return StatusCode(int.Parse(res.StatusCode ?? "500"), res);

            // Format employee name for filename
            string employeeName = "UnknownEmployee";
            if (employeeDetails?.Success == true && employeeDetails.Data != null)
            {
                var data = employeeDetails.Data;
                var nameParts = new List<string>();
                
                if (!string.IsNullOrWhiteSpace(data.FirstName))
                    nameParts.Add(data.FirstName.Trim());
                if (!string.IsNullOrWhiteSpace(data.MiddleName))
                    nameParts.Add(data.MiddleName.Trim());
                if (!string.IsNullOrWhiteSpace(data.LastName))
                    nameParts.Add(data.LastName.Trim());
                
                if (nameParts.Any())
                {
                    employeeName = string.Join("", nameParts)
                        .Replace(" ", "")
                        .Replace("-", "")
                        .Replace(".", "")
                        .Replace(",", "")
                        .Replace("'", "")
                        .Replace("\"", "");
                }
            }

            // Format filename as: payslip_employeename_month_year.pdf
            var fileName = $"payslip_{employeeName.ToLowerInvariant()}_{month:00}_{year}.pdf";

            return File(res.Data, "application/pdf", fileName);
        }

        // GET: api/PayRegisters/export-excel/{schoolId}/{year}/{month}
        [HttpGet("export-excel/{schoolId:int}/{year:int}/{month:int}")]
        [Produces("text/csv")]
        public async Task<IActionResult> ExportExcel(
            int schoolId,
            int year,
            int month,
            [FromQuery] List<Guid>? selectedUserIds,   // <-- add this
            CancellationToken ct)
        {
            if (schoolId <= 0) return BadRequest(new { message = "schoolId must be > 0." });
            if (year < 2020 || year > 2100) return BadRequest(new { message = "year is out of range." });
            if (month < 1 || month > 12) return BadRequest(new { message = "month must be 1..12." });

            // If any selected IDs were provided, export only those (still filtered to Active inside the service)
            var result = (selectedUserIds != null && selectedUserIds.Count > 0)
                ? await _svc.ExportSchoolPayrollCsvForUsersAsync(schoolId, year, month, selectedUserIds, ct)
                : await _svc.ExportSchoolPayrollCsvAsync(schoolId, year, month, ct);

            if (!result.Success || result.Data is null || result.Data.Length == 0)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var fileName = $"Payroll_{schoolId}_{year}-{month:00}.csv";
            return File(result.Data, "text/csv; charset=utf-8", fileName);
        }


    }
}
