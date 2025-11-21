using HRMS.Entity.DTO.CompanyProfileDTO;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CompanyProfilesController : ControllerBase
    {
        private readonly ICompanyProfileService _svc;
        public CompanyProfilesController(ICompanyProfileService svc) => _svc = svc;

        [HttpGet]
        public async Task<ActionResult<IEnumerable<CompanyProfileDto>>> GetAll() =>
            Ok(await _svc.GetAllAsync());

        [HttpGet("admin/{adminId:int}")]
        public async Task<ActionResult<IEnumerable<CompanyProfileDto>>> GetByAdmin(int adminId) =>
            Ok(await _svc.GetByAdminAsync(adminId));

        [HttpGet("{id:int}")]
        public async Task<ActionResult<CompanyProfileDto>> GetById(int id)
        {
            var dto = await _svc.GetByIdAsync(id);
            return dto is null ? NotFound() : Ok(dto);
        }

        [HttpPost]
        public async Task<ActionResult<CompanyProfileDto>> Create(CompanyProfileCreateDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            var created = await _svc.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<CompanyProfileDto>> Update(int id, CompanyProfileUpdateDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            var updated = await _svc.UpdateAsync(id, dto);
            return updated is null ? NotFound() : Ok(updated); // change to NoContent() if you prefer 204
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id) =>
            await _svc.DeleteAsync(id) ? NoContent() : NotFound();
    }
}

