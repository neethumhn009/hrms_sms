using HRMS.Entity.DTO.DesignationDTO;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DesignationsController : ControllerBase
    {
        private readonly IDesignationService _svc;
        public DesignationsController(IDesignationService svc) => _svc = svc;

        [HttpGet]
        public async Task<ActionResult<IEnumerable<DesignationDto>>> GetAll() =>
            Ok(await _svc.GetAllAsync());

        [HttpGet("admin/{adminId:int}")]
        public async Task<ActionResult<IEnumerable<DesignationDto>>> GetByAdmin(Guid adminId) =>
            Ok(await _svc.GetByAdminAsync(adminId));

        [HttpGet("{id:int}")]
        public async Task<ActionResult<DesignationDto>> GetById(int id)
        {
            var dto = await _svc.GetByIdAsync(id);
            return dto is null ? NotFound() : Ok(dto);
        }

        [HttpPost]
        public async Task<ActionResult<DesignationDto>> Create(DesignationCreateDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            var created = await _svc.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<DesignationDto>> Update(int id, DesignationUpdateDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            var updated = await _svc.UpdateAsync(id, dto);
            return updated is null ? NotFound() : Ok(updated); // switch to NoContent() if you prefer 204
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id) =>
            await _svc.DeleteAsync(id) ? NoContent() : NotFound();
    }
}

