// SalaryOnHoldController.cs  (replace file)
using HRMS.Entity.DTO.SalaryOnHoldDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SalaryOnHoldController : ControllerBase
    {
        private readonly ISalaryOnHoldService _service;
        public SalaryOnHoldController(ISalaryOnHoldService service) => _service = service;

        [HttpPost("create")]
        public async Task<ActionResult<Result<SalaryOnHoldDto>>> Create([FromBody] CreateSalaryOnHoldDto dto)
        {
            var res = await _service.CreateAsync(dto);
            var code = int.TryParse(res.StatusCode, out var c) ? c : (res.Success ? 201 : 400);
            return StatusCode(code, res);
        }

        // GET all by school
        [HttpGet("list/{schoolId:int}")]
        public async Task<ActionResult<Result<IEnumerable<SalaryOnHoldDto>>>> GetAllBySchool(int schoolId)
        {
            var res = await _service.GetAllBySchoolAsync(schoolId);
            var code = int.TryParse(res.StatusCode, out var c) ? c : 200;
            return StatusCode(code, res);
        }

        // PUT by object id
        [HttpPut("edit/{id:int}")]
        public async Task<ActionResult<Result<SalaryOnHoldDto>>> Edit(int id, [FromBody] SalaryOnHoldDto dto)
        {
            var res = await _service.EditAsync(id, dto);
            var code = int.TryParse(res.StatusCode, out var c) ? c : (res.Success ? 200 : 400);
            return StatusCode(code, res);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<Result<SalaryOnHoldDto?>>> GetById(int id)
        {
            var res = await _service.GetByIdAsync(id);
            var code = int.TryParse(res.StatusCode, out var c) ? c : (res.Success ? 200 : 404);
            return StatusCode(code, res);
        }

        // optional legacy
        [HttpGet("by-user/{userId:guid}")]
        public async Task<ActionResult<Result<SalaryOnHoldDto?>>> GetByUser(Guid userId)
        {
            var res = await _service.GetByUserAsync(userId);
            var code = int.TryParse(res.StatusCode, out var c) ? c : 200;
            return StatusCode(code, res);
        }

        [HttpDelete("{id:int}")]
        public async Task<ActionResult<Result<bool>>> Delete(int id)
        {
            var res = await _service.DeleteAsync(id);
            var code = int.TryParse(res.StatusCode, out var c) ? c : (res.Success ? 200 : 404);
            return StatusCode(code, res);
        }
    }
}
