
using HRMS.Entity.DTO.AssignRule;
using HRMS.Entity.DTO.AssignRuleDTO;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AssignRuleController : ControllerBase
    {
        private readonly IAssignRuleRepository _repo;
        public AssignRuleController(IAssignRuleRepository repo) => _repo = repo;

        // GET: api/assign-rules?schoolId=<int>
        [HttpGet("school/{schoolId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<List<GetAllUsersWithAssignedRulesResponse>>> GetAllUsersWithAssignedRulesAsync([FromRoute] int schoolId, CancellationToken ct)
        {
            var result = await _repo.GetAllUsersWithAssignedRulesAsync(schoolId, ct);
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }
            return Ok(result);
        }


        // GET: api/assign-rules/{id}
        [HttpGet("{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<AssignRuleDto>> Get([FromRoute] int id, CancellationToken ct)
        {
            var result = await _repo.GetAsync(id, ct);
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }
            return Ok(result);
        }

        // GET: api/assign-rules/user/{userId}/assignments
        [HttpGet("user/assignments/{userId:guid}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<AssignRuleDto>> GetUserRuleAssignments([FromRoute] Guid userId, CancellationToken ct)
        {
            var result = await _repo.GetUserRuleAssignmentsAsync(userId, ct);
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }
            return Ok(result);
        }



        // POST (single user): api/assign-rules
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<object>> Create([FromBody] CreateAssignRuleDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            var result = await _repo.CreateAsync(dto, ct);
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            // Return the first created ID for location header, but include all IDs in response
            var firstId = result.Data?.FirstOrDefault() ?? 0;
            return CreatedAtAction(nameof(Get), new { id = firstId }, result);
        }

        // POST (bulk users): api/assign-rules/bulk
        [HttpPost("bulk")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<object>> CreateBulk([FromBody] CreateAssignRuleBulkDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            var result = await _repo.CreateBulkAsync(dto, ct);
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }


        [HttpPut("{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Update([FromRoute] int id, [FromBody] CreateAssignRuleDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            var result = await _repo.UpdateAsync(id, dto, ct);
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        [HttpDelete("{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Delete(int id, [FromQuery] int schoolId, CancellationToken ct)
        {
            var res = await _repo.DeleteAsync(id, schoolId, ct);
            return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
        }

        [HttpPost("user/{userId:guid}/unassign")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> UnassignRules([FromRoute] Guid userId, [FromBody] UnassignRulesDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            var result = await _repo.UnassignRulesAsync(userId, dto, ct);
            return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
        }

        // DELETE (single rule): api/assign-rules/user/{userId}/rules/{ruleId}?schoolId=123&adminId=GUID
        [HttpDelete("user/{userId:guid}/rules/{ruleId:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> UnassignSingleRule(
            [FromRoute] Guid userId,
            [FromRoute] int ruleId,
            [FromQuery] int schoolId,
            [FromQuery] Guid adminId,
            CancellationToken ct)
        {
            var dto = new UnassignRulesDto
            {
                AdminId = adminId,
                SchoolId = schoolId,
                RuleIds = new List<int> { ruleId }
            };

            var result = await _repo.UnassignRulesAsync(userId, dto, ct);
            return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
        }
    
}
}
