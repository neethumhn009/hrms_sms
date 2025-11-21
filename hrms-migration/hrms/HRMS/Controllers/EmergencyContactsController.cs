using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class EmergencyContactsController : ControllerBase
    {
        private readonly IEmergencyContactRepository _repository;

        public EmergencyContactsController(IEmergencyContactRepository repository)
        {
            _repository = repository;
        }

        private static EmergencyContactDto ToDto(UserEmergencyContact c) => new()
        {
            Id = c.Id,
            UserId = c.UserId,
            Name = c.Name,
            Relationship = c.Relationship,
            PhoneNumber = c.PhoneNumber,
            AlternatePhoneNumber = c.AlternatePhoneNumber,
            IsPrimary = c.IsPrimary
        };

        // GET: api/EmergencyContacts
        [HttpGet]
        public async Task<ActionResult<Result<IEnumerable<EmergencyContactDto>>>> GetAll()
        {
            var result = await _repository.GetAllAsync();
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<IEnumerable<EmergencyContactDto>>
            {
                Success = result.Success,
                Data = result.Data?.Select(ToDto),
                Message = result.Message,
                StatusCode = result.StatusCode,
                Errors = result.Errors
            };

            return Ok(dtoResult);
        }

        // GET: api/EmergencyContacts/user/{userId}
        [HttpGet("user/{userId:guid}")]
        public async Task<ActionResult<Result<IEnumerable<EmergencyContactDto>>>> GetByUser(Guid userId)
        {
            var result = await _repository.GetByUserAsync(userId);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<IEnumerable<EmergencyContactDto>>
            {
                Success = result.Success,
                Data = result.Data?.Select(ToDto),
                Message = result.Message,
                StatusCode = result.StatusCode,
                Errors = result.Errors
            };

            return Ok(dtoResult);
        }

        // GET: api/EmergencyContacts/{id}
        [HttpGet("{id:int}")]
        public async Task<ActionResult<Result<EmergencyContactDto>>> GetById(int id)
        {
            var result = await _repository.GetByIdAsync(id);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<EmergencyContactDto>
            {
                Success = result.Success,
                Data = result.Data != null ? ToDto(result.Data) : null,
                Message = result.Message,
                StatusCode = result.StatusCode,
                Errors = result.Errors
            };

            return Ok(dtoResult);
        }

        // GET: api/EmergencyContacts/validation-rules
        [HttpGet("validation-rules")]
        public ActionResult<Result<object>> GetValidationRules()
        {
            var result = _repository.GetValidationRules();
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }

        // GET: api/EmergencyContacts/phone-validation-rules
        [HttpGet("phone-validation-rules")]
        public ActionResult<Result<object>> GetPhoneValidationRules()
        {
            var result = _repository.GetPhoneValidationRules();
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }

        // POST: api/EmergencyContacts
        [HttpPost]
        public async Task<ActionResult<Result<EmergencyContactDto>>> Create([FromBody] EmergencyContactCreateDto dto)
        {
            if (!ModelState.IsValid)
            {
                var validationResult = new Result<EmergencyContactDto>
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

            var result = await _repository.CreateEmergencyContactAsync(dto);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<EmergencyContactDto>
            {
                Success = result.Success,
                Data = result.Data != null ? ToDto(result.Data) : null,
                Message = result.Message,
                StatusCode = result.StatusCode,
                Errors = result.Errors
            };

            return CreatedAtAction(nameof(GetById), new { id = result.Data?.Id }, dtoResult);
        }

        // PUT: api/EmergencyContacts/{id}
        [HttpPut("{id:int}")]
        public async Task<ActionResult<Result<EmergencyContactDto>>> Update(int id, [FromBody] EmergencyContactCreateDto dto)
        {
            if (!ModelState.IsValid)
            {
                var validationResult = new Result<EmergencyContactDto>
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

            var result = await _repository.UpdateEmergencyContactAsync(id, dto);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var dtoResult = new Result<EmergencyContactDto>
            {
                Success = result.Success,
                Data = result.Data != null ? ToDto(result.Data) : null,
                Message = result.Message,
                StatusCode = result.StatusCode,
                Errors = result.Errors
            };

            return Ok(dtoResult);
        }

        // DELETE: api/EmergencyContacts/{id}
        [HttpDelete("{id:int}")]
        public async Task<ActionResult<Result<bool>>> Delete(int id)
        {
            var result = await _repository.DeleteAsync(id);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }

        // GET: api/EmergencyContacts/user/{userId}/stats
        [HttpGet("user/{userId:guid}/stats")]
        public async Task<ActionResult<Result<object>>> GetUserStats(Guid userId)
        {
            var result = await _repository.GetUserStatsAsync(userId);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(result);
        }
    }
}