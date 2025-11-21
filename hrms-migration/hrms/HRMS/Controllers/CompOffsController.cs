using HRMS.Entity.DTO.CompOffDTO;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CompOffsController : ControllerBase
    {
        private readonly ICompOffService _compOffInterface;
        public CompOffsController(ICompOffService svc) => _compOffInterface = svc;

        [HttpGet("get-all/{schoolId:int}")]
        public async Task<ActionResult<IEnumerable<CompOffDto>>> GetAll([FromRoute] int schoolId, CancellationToken cancellationToken)
        {
            var result = await _compOffInterface.GetAllAsync(schoolId, cancellationToken);
            return result.Success ? Ok(result.Data) : StatusCode(int.Parse(result.StatusCode ?? "500"), result.Message);
        }

        [HttpGet("user/{userId}")]
        public async Task<ActionResult<IEnumerable<CompOffDto>>> GetByUser(Guid userId)
        {
            var result = await _compOffInterface.GetByUserAsync(userId);
            return result.Success ? Ok(result.Data) : StatusCode(int.Parse(result.StatusCode ?? "500"), result.Message);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<CompOffDto>> GetById(int id)
        {
            var result = await _compOffInterface.GetByIdAsync(id);
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result.Message);

            return result.Data is null ? NotFound() : Ok(result.Data);
        }

        [HttpPost("approve/{id:int}")]
        public async Task<ActionResult<CompOffDto>> ApproveOrRejectAsync(int Id, CompOffApproveDto dto, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            var result = await _compOffInterface.ApproveOrRejectAsync(Id, dto, cancellationToken);
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }

        // [HttpPut("{id:int}")]
        // public async Task<ActionResult<CompOffDto>> Update(int id, CompOffUpdateDto dto)
        // {
        //     if (!ModelState.IsValid) return ValidationProblem(ModelState);

        //     var result = await _compOffInterface.UpdateAsync(id, dto);
        //     if (!result.Success)
        //         return StatusCode(int.Parse(result.StatusCode ?? "500"), result.Message);

        //     return result.Data is null ? NotFound() : Ok(result.Data);
        // }

        // [HttpDelete("{id:int}")]
        // public async Task<IActionResult> Delete(int id)
        // {
        //     var result = await _compOffInterface.DeleteAsync(id);
        //     if (!result.Success)
        //         return StatusCode(int.Parse(result.StatusCode ?? "500"), result.Message);

        //     return result.Data ? NoContent() : NotFound();
        // }
    }
}
