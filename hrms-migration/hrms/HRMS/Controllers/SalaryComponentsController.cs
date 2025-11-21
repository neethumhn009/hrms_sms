using HRMS.Entity.DTO.SalaryComponentDTO;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SalaryComponentsController : ControllerBase
    {
        private readonly ISalaryComponentService _svc;
        public SalaryComponentsController(ISalaryComponentService svc) => _svc = svc;

        [HttpGet("by-school")]
        public async Task<IActionResult> GetAll([FromQuery, BindRequired, Range(1, int.MaxValue)] int schoolId)
        {
            var res = await _svc.GetAllAsync(schoolId);
            return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
        }

        [HttpGet("by-admin/{adminId:guid}")]
        public async Task<IActionResult> GetByAdmin(Guid adminId)
        {
            var res = await _svc.GetByAdminAsync(adminId);
            return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] SalaryComponentCreateDto dto)
        {
            var res = await _svc.CreateAsync(dto);
            return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
        }

       
        [HttpPut("{id:int}")]
        public async Task<ActionResult<SalaryComponentDto>> Update(int id, [FromBody] SalaryComponentUpdateDto dto)
        {
            try
            {
                var updated = await _svc.UpdateAsync(id, dto);
                return updated is null ? NotFound() : Ok(updated);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, [FromQuery, BindRequired, Range(1, int.MaxValue)] int schoolId)
        {
            var res = await _svc.DeleteAsync(id, schoolId);
            return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
        }
    }
}
