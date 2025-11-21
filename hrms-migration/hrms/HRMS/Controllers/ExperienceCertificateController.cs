using HRMS.Entity.DTO;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ExperienceCertificateController : ControllerBase
    {
        private readonly IExperienceCertificateService _certificateService;

        public ExperienceCertificateController(IExperienceCertificateService certificateService)
        {
            _certificateService = certificateService;
        }

        [HttpPost("generate/{resignationId:int}")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ExperienceCertificateDto>> Generate([FromRoute] int resignationId)
        {
            var result = await _certificateService.GenerateAsync(resignationId);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return CreatedAtAction(nameof(GetById), new { id = result.Data.Id }, result);
        }

        [HttpGet("{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ExperienceCertificateDto>> GetById([FromRoute] int id)
        {
            var result = await _certificateService.GetByIdAsync(id);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return result.Data is null ? NotFound() : Ok(result);
        }

        [HttpGet("user/{userId:Guid}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<ExperienceCertificateDto>>> GetByUser([FromRoute] Guid userId)
        {
            var result = await _certificateService.GetByUserAsync(userId);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        [HttpGet("{id:int}/download/{userId:Guid}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Download([FromRoute] int id, [FromRoute] Guid userId)
        {
            var result = await _certificateService.DownloadAsync(id, userId);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return File(result.Data, "application/pdf", $"experience_certificate_{id}.pdf");
        }

        [HttpDelete("{id:int}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Delete([FromRoute] int id)
        {
            var result = await _certificateService.DeleteAsync(id);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return result.Data ? NoContent() : NotFound();
        }
    }
}