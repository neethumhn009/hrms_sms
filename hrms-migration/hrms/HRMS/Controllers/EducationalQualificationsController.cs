using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class EducationalQualificationsController : ControllerBase
    {
        private readonly IEducationalQualificationRepository _repository;

        public EducationalQualificationsController(IEducationalQualificationRepository repository)
        {
            _repository = repository;
        }

        private static EducationalQualificationDto ToDto(EducationalQualification e) => new()
        {
            Id = e.Id,
            UserId = e.UserId,
            Qualification = e.Qualification,
            Specialization = e.Specialization,
            Institution = e.Institution,
            CompletionDate = e.CompletionDate,
            Percentage = e.Percentage
        };

        // GET: api/EducationalQualifications
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [HttpGet]
        public async Task<IActionResult> GetAll(CancellationToken ct)
        {
            var result = await _repository.GetAllAsync(ct);
            if (!result.Success) return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            return Ok(result);
        }

        // GET /api/educational-qualifications/{userId}
        [HttpGet("{userId:guid}")]
        public async Task<IActionResult> GetByUser(Guid userId, CancellationToken ct)
        {
            var result = await _repository.GetByUserIdAsync(userId, ct);
            if (!result.Success) return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            return Ok(result);
        }

        // GET: api/EducationalQualifications/5
        [HttpGet("{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<Result<EducationalQualificationDto>>> GetById(int id)
        {
            var result = await _repository.GetByIdAsync(id);
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            var response = new Result<EducationalQualificationDto>
            {
                Success = true,
                Data = result.Data != null ? ToDto(result.Data) : null,
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(response);
        }

        // GET: api/EducationalQualifications/user/{userId}
        [HttpGet("user/{userId:guid}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //public async Task<ActionResult<Result<IEnumerable<EducationalQualificationDto>>>> GetByUser(Guid userId)
        //{
        //    var result = await _repository.GetByUserIdAsync(userId);
            
        //    if (!result.Success)
        //    {
        //        return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
        //    }

        //    var response = new Result<IEnumerable<EducationalQualificationDto>>
        //    {
        //        Success = true,
        //        Data = result.Data.Select(ToDto),
        //        Message = result.Message,
        //        StatusCode = result.StatusCode
        //    };

        //    return Ok(response);
        //}

        // POST: api/EducationalQualifications
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<Result<EducationalQualificationDto>>> Create([FromForm] EducationalQualificationCreateDto dto)
        {
            var result = await _repository.CreateEducationalQualificationAsync(dto);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            var response = new Result<EducationalQualificationDto>
            {
                Success = true,
                Data = ToDto(result.Data),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return CreatedAtAction(nameof(GetById), new { id = result.Data.Id }, response);
        }

        // PUT: api/EducationalQualifications/5
        [HttpPut("{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<Result<EducationalQualificationDto>>> Update(int id, [FromForm] EducationalQualificationCreateDto dto)
        {
            var result = await _repository.UpdateEducationalQualificationAsync(id, dto);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            var response = new Result<EducationalQualificationDto>
            {
                Success = true,
                Data = ToDto(result.Data),
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(response);
        }

        // DELETE: api/EducationalQualifications/5
        [HttpDelete("{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<Result<bool>>> Delete(int id)
        {
            var result = await _repository.DeleteAsync(id);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        [HttpGet("user/{userId:guid}/stats")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<Result<object>>> GetUserStats(Guid userId)
        {
            var result = await _repository.GetUserStatsAsync(userId);
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        [HttpGet("validation-rules")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public ActionResult<Result<object>> GetValidationRules()
        {
            var result = _repository.GetValidationRules();
            
            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }
    }
}