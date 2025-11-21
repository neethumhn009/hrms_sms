using HRMS.Entity.DTO.SalaryStructureDTO;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using HRMS.Services.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SalaryStructuresController : ControllerBase
    {
        private readonly ISalaryStructureService _svc;
        public SalaryStructuresController(ISalaryStructureService svc) => _svc = svc;

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] SalaryStructureCreateDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            var res = await _svc.CreateAsync(dto);
            return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
        }


        [HttpGet("{schoolId:int}")]
        public async Task<IActionResult> GetBySchool(int schoolId)
        {
            var res = await _svc.GetBySchoolAsync(schoolId);
            return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
        }

        [HttpPatch("salary-structures/{id:int}")]
        public async Task<ActionResult<Result<SalaryStructureDto?>>> Patch(int id, [FromBody] SalaryStructurePatchDto dto)
        {
            var result = await _svc.PatchAsync(id, dto);
            return StatusCode(int.Parse(result.StatusCode), result);
        }

        // POST: api/salarystructures/{id}/items?schoolId=1
        [HttpPost("{id:int}/items")]
        public async Task<IActionResult> AddItems(
            int id,
            [FromBody] SalaryStructureAddItemsDto dto,
            [FromQuery, BindRequired, Range(1, int.MaxValue)] int schoolId)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            var res = await _svc.AddItemsAsync(id, dto.Items, schoolId);
            return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
        }

     
        // DELETE: api/salarystructures/{id}/items/{itemId}?schoolId=1
        [HttpDelete("{id:int}/items/{itemId:int}")]
        public async Task<IActionResult> RemoveItem(
            int id,
            int itemId,
            [FromQuery, BindRequired, Range(1, int.MaxValue)] int schoolId)
        {
            var res = await _svc.RemoveItemAsync(id, itemId, schoolId);
            return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
        }

        // DELETE: api/salarystructures/{id}?schoolId=1
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(
            int id,
            [FromQuery, BindRequired, Range(1, int.MaxValue)] int schoolId)
        {
            var res = await _svc.DeleteAsync(id, schoolId);
            return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
        }
    }
}
