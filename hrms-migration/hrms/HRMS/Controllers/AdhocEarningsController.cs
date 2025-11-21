using HRMS.Entity.DTO.Adhoc;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using HRMS.Services.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AdhocEarningsController : ControllerBase
    {
        private readonly IAdhocEarningService _earningService;
        private readonly IAdhocEarningService _svc;
        public AdhocEarningsController(IAdhocEarningService svc) => _svc = svc;


        // GET: api/AdhocEarnings?adminId=42
        [HttpGet("school/{schoolId:int}")]
        public async Task<ActionResult<Result<IEnumerable<AdhocComponentDto>>>> GetBySchool(int schoolId)
        {
            var res = await _svc.GetBySchoolAsync(schoolId);   // use _svc, not _earningService
            var code = int.TryParse(res.StatusCode, out var c) ? c : 200;
            return StatusCode(code, res);
        }



        [HttpGet("{id:int}")]
        public async Task<ActionResult<AdhocComponentDto>> GetById(int id)
        {
            var item = await _svc.GetByIdAsync(id);
            return item is null ? NotFound() : Ok(item);
        }

        // POST: api/AdhocEarnings
        [HttpPost]
        public async Task<ActionResult<Result<AdhocComponentDto>>> Create([FromBody] AdhocComponentCreateDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            var res = await _svc.CreateAsync(dto);
            if (res.Success && res.Data != null)
            {
                return CreatedAtAction(nameof(GetById), new { id = res.Data.Id }, res);
            }
            var code = int.TryParse(res.StatusCode, out var c) ? c : 400;
            return StatusCode(code, res);
        }

        // PUT: api/AdhocEarnings/5
        [HttpPut("{id:int}")]
        public async Task<ActionResult<AdhocComponentDto>> Update(int id, [FromBody] AdhocComponentUpdateDto dto)
        {
            var updated = await _svc.UpdateAsync(id, dto);
            return updated is null ? NotFound() : Ok(updated);
        }

        // DELETE: api/AdhocEarnings/5
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, int schoolId)
        {
            var result = await _svc.DeleteWithResultAsync(id, schoolId); // <-- use rich method
            var code = int.TryParse(result.StatusCode, out var c) ? c : (result.Success ? 200 : 400);
            return StatusCode(code, result); // returns wrapper with message
        }
    }
}
