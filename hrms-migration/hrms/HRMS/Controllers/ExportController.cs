using HRMS.Entity.DTO;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    // [Authorize]
    public class ExportController : ControllerBase
    {
        private readonly IExportService _exportService;

        public ExportController(IExportService exportService)
        {
            _exportService = exportService;
        }

        /// <summary>
        /// Export employee data to Excel based on selected fields and employees
        /// </summary>
        /// <param name="request">Export configuration including selected fields and employee IDs</param>
        /// <param name="schoolId">School ID to filter users</param>
        /// <returns>Excel file with employee data</returns>
        [HttpPost("employees/{schoolId:int}")]
        public async Task<IActionResult> ExportEmployees([FromBody] ExportEmployeeRequestDto request, [FromRoute] int schoolId, CancellationToken cancellationToken)
        {
            try
            {
                var excelBytes = await _exportService.ExportEmployeeDataAsync(request, schoolId);
                
                var fileName = $"Employees_Export_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
                
                return File(excelBytes, 
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", 
                    fileName);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = $"Export failed: {ex.Message}"
                });
            }
        }
    }
}
