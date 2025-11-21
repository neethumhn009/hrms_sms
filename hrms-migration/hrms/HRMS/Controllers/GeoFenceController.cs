// Controllers/GeoFenceController.cs
using HRMS.Entity.DTO.GeoFenceDTO;
using HRMS.Services.Common.Behaviors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;

[ApiController]
[Route("api/geofence")]
public class GeoFenceController : ControllerBase
{
    private readonly IGeoFenceService _svc;

    public GeoFenceController(IGeoFenceService svc) => _svc = svc;

    // ===== WFH: set by USER (radius can be included by admin in same POST) =====
    [HttpGet("users/home-set")]
    public async Task<ActionResult<Result<List<AssignableUserDto>>>> ListHomeLocationUsers(
    [FromQuery, Required, Range(1, int.MaxValue)] int? schoolId,
    CancellationToken ct)
    {
        if (!schoolId.HasValue)
        {
            return BadRequest(new Result<List<AssignableUserDto>>
            {
                Success = false,
                Data = new(),
                Message = "schoolId is required.",
                StatusCode = "400"
            });
        }

        var result = await _svc.ListHomeLocationUsersAsync(schoolId.Value, ct);
        return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
    }


    [HttpPost("home")]
    public async Task<ActionResult<Result<HomeFenceDto>>> SetHomeLocation([FromBody][Required] SetHomeLocationRequest req, CancellationToken ct)
        => Ok(await _svc.SetHomeLocationAsync(req, ct));

    [HttpPatch("home/radius")] 
    public async Task<ActionResult<Result<HomeFenceDto>>> SetHomeRadius(
    [FromBody][Required] SetHomeRadiusRequest req,
    CancellationToken ct)
    => Ok(await _svc.SetHomeRadiusAsync(req, ct));

    /// <summary>Get user's Home (WFH) fence.</summary>
    [HttpGet("home/{userId:guid}")]
    public async Task<ActionResult<Result<HomeFenceDto>>> GetHomeFence([FromRoute] Guid userId, CancellationToken ct)
        => Ok(await _svc.GetHomeFenceAsync(userId, ct));


    /// <summary>Delete/reset a user's HomeLocation (admin only; requires AdminId with 'hrms_admin').</summary>
    [HttpDelete("home/{userId:guid}")]
    public async Task<ActionResult<Result<bool>>> DeleteHomeLocation(
        [FromRoute] Guid userId,
        [FromQuery] Guid adminId,
        CancellationToken ct)
        => Ok(await _svc.DeleteHomeLocationAsync(userId, adminId, ct));

    // ===== WFO: managed by ADMIN =====

    [HttpGet("users/active")]
    public async Task<ActionResult<Result<List<AssignableUserDto>>>> ListActiveUsersWithBranch(
     [FromQuery, Required, Range(1, int.MaxValue)] int? schoolId,
     CancellationToken ct)
    {
        if (!schoolId.HasValue)
        {
            return BadRequest(new Result<List<AssignableUserDto>>
            {
                Success = false,
                Data = new(),
                Message = "schoolId is required.",
                StatusCode = "400"
            });
        }

        var result = await _svc.ListActiveUsersWithBranchAsync(schoolId.Value, ct);
        return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
    }


    /// <summary>Create a branch location (requires AdminId with 'hrms_admin').</summary>
    [HttpPost("branch")]
    public async Task<ActionResult<Result<BranchFenceDto>>> CreateBranch([FromBody] CreateBranchLocationRequest req, CancellationToken ct)
        => Ok(await _svc.CreateBranchAsync(req, ct));

    /// <summary>Update a branch location (requires AdminId with 'hrms_admin').</summary>
    [HttpPut("branch/{id:int}")]
    public async Task<ActionResult<Result<BranchFenceDto>>> UpdateBranch([FromRoute] int id, [FromBody] UpdateBranchLocationRequest req, CancellationToken ct)
        => Ok(await _svc.UpdateBranchAsync(id, req, ct));

    /// <summary>Unassign a single user from a branch (requires AdminId with 'hrms_admin').</summary>
    [HttpPost("branch/unassign")]
    public async Task<ActionResult<Result<bool>>> UnassignBranch([FromBody] UnassignBranchRequest req, CancellationToken ct)
        => Ok(await _svc.UnassignBranchAsync(req, ct));


    /// <summary>Unassign ALL users from a branch (requires AdminId with 'hrms_admin').</summary>
    [HttpPost("branch/unassign-all")]
    public async Task<ActionResult<Result<int>>> UnassignAllFromBranch(
        [FromQuery] int branchId,
        [FromQuery] int schoolId,
        [FromQuery] Guid adminId,
        CancellationToken ct)
        => Ok(await _svc.UnassignAllFromBranchAsync(branchId, schoolId, adminId, ct));


    /// <summary>Delete a branch location (requires AdminId with 'hrms_admin').</summary>
    [HttpDelete("branch/{id:int}")]
    public async Task<ActionResult<Result<bool>>> DeleteBranch(
     [FromRoute] int id,
     [FromQuery] int schoolId,
     [FromQuery] Guid adminId,
     CancellationToken ct)
     => Ok(await _svc.DeleteBranchAsync(id, schoolId, adminId, ct));

    /// <summary>List all active branches for a School (requires AdminId with 'hrms_admin').</summary>
    [HttpGet("branch")]
    public async Task<ActionResult<Result<List<BranchFenceDto>>>> ListBranches([FromQuery] int schoolId, [FromQuery] Guid adminId, CancellationToken ct)
        => Ok(await _svc.ListBranchesAsync(schoolId, adminId, ct));

    /// <summary>Assign a branch to an employee (requires AdminId with 'hrms_admin').</summary>
    [HttpPost("branch/assign")]
    public async Task<ActionResult<Result<bool>>> AssignBranch([FromBody] AssignBranchRequest req, CancellationToken ct)
        => Ok(await _svc.AssignBranchAsync(req, ct));

    /// <summary>Get the assigned branch fence for a user (optionally scoped by school/admin).</summary>
    [HttpGet("branch/by-user/{userId:guid}")]
    public async Task<ActionResult<Result<BranchFenceDto>>> GetBranchByUser([FromRoute] Guid userId, [FromQuery] int schoolId, [FromQuery] Guid adminId, CancellationToken ct)
        => Ok(await _svc.GetBranchByUserAsync(userId, schoolId, adminId, ct));
}
