using HRMS.Entity.DTO.Adhoc;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AdhocsController : ControllerBase
    {
        private readonly IAdhocService _adhocService;
        private readonly IAdhocEarningService _earningService;
        private readonly IAdhocDeductionService _deductionService;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<AdhocsController> _logger;

        public AdhocsController(
            IAdhocService adhocService,
            IAdhocEarningService earningService,
            IAdhocDeductionService deductionService,
            IGenericUserClientRepository userClient,
            ILogger<AdhocsController> logger)
        {
            _adhocService = adhocService;
            _earningService = earningService;       // fixes _earningService missing
            _deductionService = deductionService;   // fixes _deductionService missing
            _userClient = userClient;               // fixes _userClient missing
            _logger = logger;
        }

        // ===== CREATE =====
        [HttpPost("create")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<Result<AdhocDto>>> Create([FromBody] AdhocCreateDto dto)
        {
            var res = await _adhocService.CreateAsync(dto);
            var code = int.TryParse(res.StatusCode, out var c) ? c : 200;
            return StatusCode(code, res);
        }

        [HttpGet("school/{schoolId:int}")]
        public async Task<ActionResult<Result<IEnumerable<AdhocDto>>>> GetBySchool(
        int schoolId, [FromQuery] int? year, [FromQuery] int? month, [FromQuery] AdhocComponentType? type)
        {
            var res = await _adhocService.GetBySchoolAsync(schoolId, year, month, type);
            var code = int.TryParse(res.StatusCode, out var c) ? c : 200;
            return StatusCode(code, res);
        }

        // ===== GET BY USER =====
        [HttpGet("user/{userId:guid}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<Result<IEnumerable<AdhocDto>>>> GetByUser(Guid userId,int schoolId, [FromQuery] int? year, [FromQuery] int? month)
        {
            var result = await _adhocService.GetByUserAsync(userId,schoolId, year, month);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }

        // ===== UPDATE =====
        [HttpPut("update/{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<Result<AdhocDto?>>> Update(int id, [FromBody] AdhocUpdateDto dto)
        {
            var result = await _adhocService.UpdateAsync(id, dto);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }

        // ===== DELETE =====
        [HttpDelete("delete/{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<Result<bool>>> Delete(int id, int schoolId)
        {
            var result = await _adhocService.DeleteAsync(id,schoolId);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }
    }
}
