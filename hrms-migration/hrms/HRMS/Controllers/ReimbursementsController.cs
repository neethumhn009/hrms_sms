using HRMS.Entity.DTO.ReimbursementDTO;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;

[ApiController]
[Route("api/[controller]")]
public class ReimbursementsController : ControllerBase
{
    private readonly IReimbursementService _svc;
    public ReimbursementsController(IReimbursementService svc) => _svc = svc;

    // ---------- GET ----------
    // GET api/reimbursements?schoolId=123
    [HttpGet]
    public async Task<IActionResult> GetAll(
    [FromQuery, Required, Range(1, int.MaxValue)] int? schoolId)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState); // optional if [ApiController] is present

        var res = await _svc.GetAllAsync(schoolId.Value);
        return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
    }


    [HttpGet("user/{userId:guid}/all")]
    public async Task<IActionResult> GetAllByUser(Guid userId, CancellationToken ct)
    {
        var res = await _svc.GetAllByUserIdAsync(userId, ct);
        return StatusCode(int.Parse(res.StatusCode ?? "200"), res);
    }

    //[HttpGet("user/{userId:guid}/latest")]
    //public async Task<IActionResult> GetLatestByUser(Guid userId, CancellationToken ct)
    //{
    //    var res = await _svc.GetByUserIdAsync(userId, ct);
    //    return StatusCode(int.Parse(res.StatusCode ?? "200"), res);
    //}



    // ---------- POST (Create) ----------
    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Create([FromForm] ReimbursementCreateDto dto)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var res = await _svc.CreateAsync(dto);
        return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
    }

    // ---------- POST (Approve/Reject/Pending) ----------

    [HttpPost("{id:int}/approve/{adminId:guid}")]
    public async Task<IActionResult> Approve(
    int id,
    Guid adminId,
    [FromQuery, BindRequired, Range(1, int.MaxValue)] int schoolId)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var body = new ReimbursementApproveRequest { AdminId = adminId, SchoolId = schoolId };
        var res = await _svc.ApproveAsync(id, body);
        return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
    }

    [HttpPost("{id:int}/reject/{adminId:guid}")]
    public async Task<IActionResult> Reject(
        int id,
        Guid adminId,
        [FromQuery, BindRequired, Range(1, int.MaxValue)] int schoolId)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var body = new ReimbursementRejectRequest { AdminId = adminId, SchoolId = schoolId };
        var res = await _svc.RejectAsync(id, body);
        return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
    }

    [HttpPost("{id:int}/pending")]
    public async Task<IActionResult> SetPending(
    int id,
    [FromBody] ReimbursementPendingRequest body,
    CancellationToken ct)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var res = await _svc.SetPendingAsync(id, body, ct);
        return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
    }
    // ---------- DELETE ----------
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, [FromQuery] int schoolId, CancellationToken ct)
    {
        var res = await _svc.DeleteAsync(id, schoolId, ct);
        return StatusCode(int.Parse(res.StatusCode ?? "500"), res);
    }
}

