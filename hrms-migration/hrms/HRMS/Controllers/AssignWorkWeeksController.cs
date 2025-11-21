using HRMS.Entity.DTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HRMS.Services.Common;
using HRMS.Services.Common.Constant;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/assignworkweeks")]
    public class AssignWorkWeeksController : ControllerBase
    {
        private readonly IAssignWorkWeekRepository _repo;
        private readonly IWorkWeekRepository _workWeekRepo;

        public AssignWorkWeeksController(IAssignWorkWeekRepository repo, IWorkWeekRepository workWeekRepo)
        {
            _repo = repo;
            _workWeekRepo = workWeekRepo;
        }

        // Individual assignment endpoint
        [HttpPost("assign")]
        public async Task<ActionResult<Result<object>>> AssignToUsers([FromBody] AssignWorkWeekToUsersDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid) 
                return ValidationProblem(ModelState);

            var result = await _repo.AssignToUsersAsync(dto, ct);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var responseResult = new Result<object>
            {
                Success = true,
                Data = new
                {
                    Message = $"WorkWeek rule assigned to {result.Data.Count} users",
                    AssignedCount = result.Data.Count,
                    RuleId = dto.WorkWeekRuleId,
                    UserIds = dto.UserIds,
                    EffectiveFrom = dto.EffectiveFrom
                },
                Message = result.Message,
                StatusCode = result.StatusCode
            };

            return Ok(responseResult);
        }

        // Main endpoint for your checkbox UI scenario
        [HttpPost("bulk-assign")]
        public async Task<ActionResult<Result<object>>> BulkAssign([FromBody] BulkAssignWorkWeekDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid) 
                return ValidationProblem(ModelState);

            var result = await _repo.BulkAssignAsync(dto, ct);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var responseResult = new Result<object>
            {
                Success = true,
                Data = new
                {
                    Message = "WorkWeek rule assigned successfully.",
                    Details = result.Data
                },
                Message = result.Message,
                StatusCode = result.StatusCode
            };
                
            return Ok(responseResult);
        }

        // Get employees with their current assignments (for your UI table)
        [HttpGet("employees/{schoolId:int}")]
        public async Task<ActionResult<Result<IEnumerable<EmployeeInfoDto>>>> GetEmployeesWithAssignments(int schoolId, CancellationToken ct)
        {
            if (schoolId <= 0)
            {
                return BadRequest(new Result<IEnumerable<EmployeeInfoDto>>
                {
                    Success = false,
                    Data = null,
                    Message = "SchoolId is required and must be greater than 0",
                    StatusCode = "400"
                });
            }

            // Use the new method that gets ALL users with optional assignments for specific school
            var result = await _repo.GetAllUsersWithOptionalAssignmentsAsync(schoolId, ct);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            if (result.Data == null || !result.Data.Any())
            {
                return Ok(new Result<IEnumerable<EmployeeInfoDto>>
                {
                    Success = true,
                    Data = Enumerable.Empty<EmployeeInfoDto>(),
                    Message = "No users found for this school.",
                    StatusCode = "200"
                });
            }

            return Ok(result);
        }

        // Get available rules for dropdown selection
        [HttpGet("available-rules")]
        public async Task<ActionResult<Result<IEnumerable<object>>>> GetAvailableRules(CancellationToken ct)
        {
            var result = await _workWeekRepo.ListAsync(ct);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            if (result.Data == null)
            {
                return Ok(new Result<IEnumerable<object>>
                {
                    Success = true,
                    Data = Enumerable.Empty<object>(),
                    Message = "No rules available",
                    StatusCode = "200"
                });
            }

            var rulesData = result.Data.Select(r => new { r.Id, r.RuleName, r.Description });
            
            return Ok(new Result<IEnumerable<object>>
            {
                Success = true,
                Data = rulesData,
                Message = "Available rules retrieved successfully",
                StatusCode = "200"
            });
        }

        [HttpGet("user/{userId:guid}")]
        public async Task<ActionResult<Result<IEnumerable<AssignmentResponseDto>>>> GetUserAssignments(Guid userId, CancellationToken ct)
        {
            var result = await _repo.GetUserAssignmentsAsync(userId, ct);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            var response = result.Data.Select(a => new AssignmentResponseDto(
                a.Id,
                a.WorkWeekRuleId,
                a.WorkWeekRule?.RuleName,
                a.UserId,
                a.EffectiveFrom,
                a.CreatedAt
            ));

            return Ok(new Result<IEnumerable<AssignmentResponseDto>>
            {
                Success = true,
                Data = response,
                Message = result.Message,
                StatusCode = result.StatusCode
            });
        }

        [HttpDelete("user/{userId:guid}/rule/{ruleId:int}")]
            public async Task<ActionResult<Result<object>>> RemoveUserAssignment(Guid userId, int ruleId, CancellationToken ct)
        {
            var result = await _repo.RemoveUserAssignmentAsync(userId, ruleId, ct);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(new Result<object>
            {
                Success = true,
                Data = new { Message = "Assignment deleted successfully." },
                Message = result.Message,
                StatusCode = result.StatusCode
            });
        }

        // PUT: api/assignworkweeks/user/{userId}/rule/{ruleId}
        [HttpPut("user/{userId:guid}/rule/{ruleId:int}")]
        public async Task<ActionResult<Result<object>>> UpdateAssignment(Guid userId, int ruleId, [FromBody] UpdateAssignWorkWeekDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid) 
                return ValidationProblem(ModelState);

            // Get existing assignment for comparison
            var existingResult = await _repo.GetAssignmentAsync(userId, ruleId, ct);
            if (!existingResult.Success)
                return StatusCode(int.Parse(existingResult.StatusCode ?? "500"), existingResult);

            if (existingResult.Data == null)
            {
                return NotFound(new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = "Assignment not found for this user and rule.",
                    StatusCode = "404"
                });
            }

            var result = await _repo.UpdateAssignmentAsync(userId, ruleId, dto.EffectiveFrom, dto.AdminId, dto.NewWorkWeekRuleId, ct);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(new Result<object>
            {
                Success = true,
                Data = new
                {
                    Message = "WorkWeek assignment updated successfully.",
                    Assignment = new AssignmentResponseDto(
                        result.Data.Id,
                        result.Data.WorkWeekRuleId,
                        result.Data.WorkWeekRule?.RuleName,
                        result.Data.UserId,
                        result.Data.EffectiveFrom,
                        result.Data.CreatedAt
                    ),
                    PreviousEffectiveDate = existingResult.Data.EffectiveFrom,
                    NewEffectiveDate = result.Data.EffectiveFrom,
                    PreviousRuleId = existingResult.Data.WorkWeekRuleId,
                    NewRuleId = result.Data.WorkWeekRuleId,
                    RuleChanged = dto.NewWorkWeekRuleId.HasValue && dto.NewWorkWeekRuleId.Value != ruleId
                },
                Message = result.Message,
                StatusCode = result.StatusCode
            });
        }

        // PUT: api/assignworkweeks/bulk-update
        [HttpPut("bulk-update")]
        public async Task<ActionResult<Result<object>>> BulkUpdateAssignments([FromBody] BulkUpdateAssignWorkWeekDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            var result = await _repo.BulkUpdateAssignmentsAsync(dto, ct);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            
            if (result.Data.UpdatedCount == 0)
            {
                return NotFound(new Result<object>
                {
                    Success = false,
                    Data = null,
                    Message = "No assignments found to update.",
                    StatusCode = "404"
                });
            }

            return Ok(new Result<object>
            {
                Success = true,
                Data = new
                {
                    Message = $"Successfully updated {result.Data.UpdatedCount} assignments.",
                    Details = result.Data
                },
                Message = result.Message,
                StatusCode = result.StatusCode
            });
        }

        [HttpPost]
        public async Task<ActionResult<Result<object>>> Create([FromBody] AssignWorkWeekToUsersDto dto)
        {
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            var result = await _repo.AssignToUsersAsync(dto);
            
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            return Ok(new Result<object>
            {
                Success = true,
                Data = new
                {
                    Message = $"WorkWeek rule assigned to {result.Data.Count} users",
                    AssignedCount = result.Data.Count,
                    RuleId = dto.WorkWeekRuleId,
                    UserIds = dto.UserIds,
                    EffectiveFrom = dto.EffectiveFrom
                },
                Message = result.Message,
                StatusCode = result.StatusCode
            });
        }
    }
}