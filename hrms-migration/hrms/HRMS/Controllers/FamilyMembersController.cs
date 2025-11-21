using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class FamilyMembersController : ControllerBase
    {
        private readonly IFamilyMemberRepository _repository;

        public FamilyMembersController(IFamilyMemberRepository repository)
        {
            _repository = repository;
        }

        private static FamilyMemberDto ToDto(FamilyMember f) => new()
        {
            Id = f.Id,
            UserId = f.UserId,
            Name = f.Name,
            Relationship = f.Relationship,
            DateOfBirth = f.DateOfBirth,
            IsDependent = f.IsDependent
        };

        // GET: api/FamilyMembers
        [HttpGet]
        public async Task<ActionResult<Result<IEnumerable<FamilyMemberDto>>>> GetAll()
        {
            var result = await _repository.GetAllAsync();
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<IEnumerable<FamilyMemberDto>>
            {
                Success = result.Success,
                Data = result.Data?.Select(ToDto),
                Message = result.Message,
                StatusCode = result.StatusCode,
                Errors = result.Errors
            };

            return Ok(dtoResult);
        }

        // GET: api/FamilyMembers/user/{userId}
        [HttpGet("user/{userId:guid}")]
        public async Task<ActionResult<Result<IEnumerable<FamilyMemberDto>>>> GetByUser(Guid userId)
        {
            var result = await _repository.GetByUserAsync(userId);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<IEnumerable<FamilyMemberDto>>
            {
                Success = result.Success,
                Data = result.Data?.Select(ToDto),
                Message = result.Message,
                StatusCode = result.StatusCode,
                Errors = result.Errors
            };

            return Ok(dtoResult);
        }

        // GET: api/FamilyMembers/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<Result<FamilyMemberDto>>> GetById(int id)
        {
            var result = await _repository.GetByIdAsync(id);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<FamilyMemberDto>
            {
                Success = result.Success,
                Data = result.Data != null ? ToDto(result.Data) : null,
                Message = result.Message,
                StatusCode = result.StatusCode,
                Errors = result.Errors
            };

            return Ok(dtoResult);
        }

        // POST: api/FamilyMembers
        [HttpPost]
        public async Task<ActionResult<Result<FamilyMemberDto>>> Create([FromBody] FamilyMemberCreateDto dto)
        {
            if (!ModelState.IsValid)
            {
                var validationResult = new Result<FamilyMemberDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Validation failed.",
                    StatusCode = "400",
                    Errors = ModelState.SelectMany(x => x.Value!.Errors)
                        .Select((e, i) => new Errors { Id = i + 1, ErrorMessage = e.ErrorMessage, ErrorCode = 400 })
                        .ToList()
                };
                return BadRequest(validationResult);
            }

            var result = await _repository.CreateFamilyMemberAsync(
                dto.UserId, dto.Name, dto.Relationship, dto.DateOfBirth, dto.IsDependent);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<FamilyMemberDto>
            {
                Success = result.Success,
                Data = result.Data != null ? ToDto(result.Data) : null,
                Message = result.Message,
                StatusCode = result.StatusCode,
                Errors = result.Errors
            };

            return CreatedAtAction(nameof(GetById), new { id = result.Data?.Id }, dtoResult);
        }

        // PUT: api/FamilyMembers/5
        [HttpPut("{id:int}")]
        public async Task<ActionResult<Result<FamilyMemberDto>>> Update(int id, [FromBody] FamilyMemberCreateDto dto)
        {
            if (!ModelState.IsValid)
            {
                var validationResult = new Result<FamilyMemberDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Validation failed.",
                    StatusCode = "400",
                    Errors = ModelState.SelectMany(x => x.Value!.Errors)
                        .Select((e, i) => new Errors { Id = i + 1, ErrorMessage = e.ErrorMessage, ErrorCode = 400 })
                        .ToList()
                };
                return BadRequest(validationResult);
            }

            var result = await _repository.UpdateFamilyMemberAsync(
                id, dto.UserId, dto.Name, dto.Relationship, dto.DateOfBirth, dto.IsDependent);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<FamilyMemberDto>
            {
                Success = result.Success,
                Data = result.Data != null ? ToDto(result.Data) : null,
                Message = result.Message,
                StatusCode = result.StatusCode,
                Errors = result.Errors
            };

            return Ok(dtoResult);
        }

        // DELETE: api/FamilyMembers/5
        [HttpDelete("{id:int}")]
        public async Task<ActionResult<Result<bool>>> Delete(int id)
        {
            var result = await _repository.DeleteAsync(id);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }

        // GET: api/FamilyMembers/user/{userId}/stats
        [HttpGet("user/{userId:guid}/stats")]
        public async Task<ActionResult<Result<object>>> GetUserStats(Guid userId)
        {
            var result = await _repository.GetUserStatsAsync(userId);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }

        // GET: api/FamilyMembers/validation-rules
        [HttpGet("validation-rules")]
        public ActionResult<Result<object>> GetValidationRules()
        {
            var result = _repository.GetValidationRules();
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }
    }
}