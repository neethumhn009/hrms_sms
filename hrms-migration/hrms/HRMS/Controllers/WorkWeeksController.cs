using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static HRMS.Entity.Models.WorkWeekExtensions;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/workweekrules")]
    public class WorkWeeksController : ControllerBase
    {
        private readonly IWorkWeekRepository _repo;
        public WorkWeeksController(IWorkWeekRepository repo) => _repo = repo;

        [HttpPost]
        public async Task<ActionResult<Result<WorkWeek>>> Create([FromBody] CreateWorkWeekDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            var result = await _repo.CreateAsync(dto, ct);
            
            if (!result.Success)
                return BadRequest(new { Message = result.Message });

            return CreatedAtAction(nameof(Get), new { id = result.Data!.Id }, result);
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<Result<WorkWeek>>> Update(int id, [FromBody] CreateWorkWeekDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid) 
                return ValidationProblem(ModelState);

            var result = await _repo.UpdateAsync(id, dto, ct);
            
            if (!result.Success)
                return BadRequest(new { Message = result.Message });

            return Ok(result);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<Result<object>>> Get(int id, CancellationToken ct)
        {
            var result = await _repo.GetByIdAsync(id, ct);
            
            if (!result.Success || result.Data == null)
                return NotFound(new { Message = result.Message ?? "WorkWeek rule not found." });

            var r = result.Data;
            var cells = new List<object>(35);
            for (int w = 1; w <= 5; w++)
                for (int d = 1; d <= 7; d++)
                    cells.Add(new { WeekNumber = w, DayOfWeek = d, DayType = (int)r.GetCell(w, d) });

            bool? isHalf = r.HalfDay;
            var responseData = new { r.Id, r.RuleName, r.Description, r.OffDay, IsHalfDay = isHalf, Cells = cells };

            return Ok(new Result<object>
            {
                Success = true,
                Data = responseData,
                Message = "WorkWeek rule retrieved successfully."
            });
        }

        [HttpGet("school/{schoolId:int}")]
        public async Task<ActionResult<Result<IEnumerable<object>>>> GetBySchool(int schoolId, CancellationToken ct)
        {
            var result = await _repo.GetBySchoolIdAsync(schoolId, ct);
            
            if (!result.Success)
                return BadRequest(new { Message = result.Message });

            if (result.Data == null || !result.Data.Any())
            {
                return Ok(new Result<IEnumerable<object>>
                {
                    Success = true,
                    Data = Enumerable.Empty<object>(),
                    Message = $"No work week rules found for SchoolId {schoolId}"
                });
            }

            // Get the actual data from the Result
            var workWeekData = result.Data;
            var responseData = workWeekData.Select(r => new
            {
                r.Id,
                r.RuleName,
                r.Description,
                r.OffDay,
                r.HalfDay
            });

            return Ok(new Result<IEnumerable<object>>
            {
                Success = true,
                Data = responseData,
                Message = $"Retrieved {workWeekData.Count()} work week rules for school {schoolId}."
            });
        }

        [HttpGet]
        public async Task<ActionResult<Result<IEnumerable<object>>>> List(CancellationToken ct)
        {
            var result = await _repo.ListAsync(ct);
            
            if (!result.Success)
                return BadRequest(new { Message = result.Message });

            if (result.Data == null)
            {
                return Ok(new Result<IEnumerable<object>>
                {
                    Success = true,
                    Data = Enumerable.Empty<object>(),
                    Message = "No work week rules found."
                });
            }

            // Extract the actual data from the Result wrapper
            var workWeekList = result.Data;
            var responseData = workWeekList.Select(r => new { r.Id, r.RuleName, r.Description, r.OffDay });

            return Ok(new Result<IEnumerable<object>>
            {
                Success = true,
                Data = responseData,
                Message = $"Retrieved {workWeekList.Count} work week rules successfully."
            });
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult<Result<bool>>> Delete(int id, CancellationToken ct)
        {
            var result = await _repo.DeleteAsync(id, ct);
            
            if (!result.Success)
                return NotFound(new { Message = result.Message });

            return Ok(result);
        }
    }
}