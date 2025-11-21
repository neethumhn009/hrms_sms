using HRMS.Entity.DTO.AssignSalaryStructureDTO;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AssignSalaryStructuresController : ControllerBase
    {
        private readonly IAssignSalaryStructureService _svc;
        public AssignSalaryStructuresController(IAssignSalaryStructureService svc) => _svc = svc;

        [HttpPost]
        public async Task<ActionResult<Result<AssignSalaryStructureDto>>> Create([FromBody] AssignSalaryStructureCreateDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            var result = await _svc.CreateAsync(dto);
            var code = int.Parse(result.StatusCode ?? (result.Success ? "201" : "500"));
            if (code == 201) return StatusCode(201, result);
            return StatusCode(code, result);
        }
        [HttpPost("bulk/{schoolId:int}")]
        public async Task<ActionResult<Result<BulkAssignSalaryStructureResponseDto>>> BulkAssign(
        int schoolId, [FromBody] BulkAssignSalaryStructureCreateDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            var result = await _svc.BulkAssignAsync(dto, schoolId);
            var code = int.TryParse(result.StatusCode, out var statusCode) ? statusCode : 500;
            return StatusCode(code, result);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<Result<AssignSalaryStructureDto?>>> GetById(int id)
        {
            var result = await _svc.GetByIdAsync(id);
            var code = int.Parse(result.StatusCode ?? (result.Success ? "200" : "500"));
            return StatusCode(code, result);
        }

        [HttpGet("user/{userId:guid}/active")]
        public async Task<ActionResult<Result<AssignSalaryStructureDto?>>> GetActiveByUser(Guid userId)
        {
            var result = await _svc.GetActiveByUserAsync(userId);
            var code = int.Parse(result.StatusCode ?? (result.Success ? "200" : "500"));
            return StatusCode(code, result);
        }

        [HttpGet("user/{userId:guid}/history")]
        public async Task<ActionResult<Result<IEnumerable<AssignSalaryStructureDto>>>> GetHistoryByUser(Guid userId)
        {
            var result = await _svc.GetHistoryByUserAsync(userId);
            var code = int.Parse(result.StatusCode ?? (result.Success ? "200" : "500"));
            return StatusCode(code, result);
        }

        [HttpGet("by-structure/{structureId:int}")]
        public async Task<ActionResult<Result<IEnumerable<AssignSalaryStructureDto>>>> GetByStructure(int structureId)
        {
            var result = await _svc.GetByStructureAsync(structureId);
            var code = int.Parse(result.StatusCode ?? (result.Success ? "200" : "500"));
            return StatusCode(code, result);
        }

        [HttpDelete("{id:int}")]
        public async Task<ActionResult<Result<bool>>> Delete(int id)
        {
            var result = await _svc.DeleteAsync(id);
            var code = int.Parse(result.StatusCode ?? (result.Success ? "204" : "500"));
            return StatusCode(code, result);
        }

        [HttpGet("school/{schoolId:int}")]
        public async Task<ActionResult<Result<IEnumerable<AssignSalaryStructureUserRowDto>>>> GetUsersWithRulesBySchool(int schoolId)
        {
            var result = await _svc.GetUsersWithRulesBySchoolAsync(schoolId);
            var code = int.Parse(result.StatusCode ?? (result.Success ? "200" : "500"));
            return StatusCode(code, result);
        }
    }
}
