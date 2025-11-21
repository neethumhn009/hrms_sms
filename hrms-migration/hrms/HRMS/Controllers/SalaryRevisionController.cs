// SalaryRevisionController.cs
using HRMS.Entity.DTO.SalaryRevisionDTO;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SalaryRevisionController : ControllerBase
    {
        private readonly ISalaryRevisionService _revisionService;
        public SalaryRevisionController(ISalaryRevisionService revisionService) => _revisionService = revisionService;


        [HttpGet("school/{schoolId}")]
        [ProducesResponseType(typeof(Result<IEnumerable<SalaryRevisionDto>>), 200)]
        [ProducesResponseType(400)]
        public Task<Result<IEnumerable<SalaryRevisionDto>>> GetAllBySchoolAsync(
             [FromRoute] int schoolId,
             [FromQuery, BindRequired, Range(2000, 2100)] int year,  // ✅ required & validated
             [FromQuery, BindRequired, Range(1, 12)] int month)      // ✅ required & validated
             => _revisionService.GetAllBySchoolAsync(schoolId, year, month);

        [HttpGet("{userId:guid}")]
        public async Task<IActionResult> GetRevision(Guid userId, [FromQuery][Required] int schoolId)
        {
            var result = await _revisionService.GetRevisionByUserAsync(userId, schoolId);
            return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
        }

        [HttpPut("{assignmentId:int}")]
        public async Task<IActionResult> EditSalaryRevision(int assignmentId, [FromBody] EditSalaryRevisionDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            var res = await _revisionService.UpdateSalaryRevisionAsync(assignmentId, dto);
            return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
        }
    }
}
