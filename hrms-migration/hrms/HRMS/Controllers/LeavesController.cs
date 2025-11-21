using HRMS.Entity.DTO.LeaveDTO;
using HRMS.Entity.DTO.notificationDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using HRMS.Services.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class LeavesController : ControllerBase
    {
        private readonly ILeaveService _svc;
        private readonly IGenericUserClientRepository _userClient;
        private readonly INotificationRepository _notification;
        private readonly ISmsApiClient _smsApiClient;
        private readonly ILogger<LeavesController> _logger;

        // Add the following field to the LeavesController class
        public LeavesController(ILeaveService svc, IGenericUserClientRepository userClient,
            ISmsApiClient smsApiClient,
        ILogger<LeavesController> logger, 
        INotificationRepository notification)
        {
            _svc = svc ?? throw new ArgumentNullException(nameof(svc));
            _userClient = userClient ?? throw new ArgumentNullException(nameof(userClient));
            _smsApiClient = smsApiClient ?? throw new ArgumentNullException(nameof(smsApiClient));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _notification = notification;
        }
        [HttpGet("school/{schoolId:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<Result<IEnumerable<LeaveResponseDto>>>> GetBySchool(
       [FromRoute] int schoolId,
       CancellationToken ct)
        {
            // Service is not school-scoped yet — return all leaves for now.
            var data = await _svc.GetAllAsync();

            var result = new Result<IEnumerable<LeaveResponseDto>>
            {
                Success = true,
                Data = data,
                Message = "OK",
                StatusCode = "200"
            };

            return Ok(result);
        }

        [HttpGet("my/{userId:guid}")]
        public async Task<ActionResult<IEnumerable<LeaveResponseDto>>> GetMine(Guid userId) =>
            Ok(await _svc.GetByUserAsync(userId));

        [HttpGet("{id:int}")]
        public async Task<ActionResult<Result<LeaveResponseDto?>>> GetById(int id)
        {
            var result = await _svc.GetByIdAsync(id);
            var code = int.TryParse(result.StatusCode, out var c) ? c : (result.Success ? 200 : 404);
            return StatusCode(code, result);
        }

        [HttpPost("apply/{userId:guid}")]
        //public async Task<ActionResult<Result<LeaveResponseDto>>> Apply(Guid userId, LeaveRequestDto dto)
        //{
        //    var result = await _svc.ApplyAsync(userId, dto);
        //    if (!result.Success)
        //        return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

        //    return CreatedAtAction(nameof(GetById), new { id = result.Data!.Id }, result);

        //}
        //
        public async Task<ActionResult<Result<LeaveResponseDto>>> Apply(Guid userId, [FromBody] LeaveRequestDto dto)
        {
            // 1) Apply leave
            var result = await _svc.ApplyAsync(userId, dto);
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

          
        
            try
            {
                // 2) Short-circuit if any service missing (defensive)
                if (_userClient is null || _smsApiClient is null || _notification is null)
                {
                    _logger.LogWarning("Notification skipped due to missing services. userClient:{HasUser} smsApi:{HasSms} notif:{HasNotif}",
                        _userClient != null, _smsApiClient != null, _notification != null);
                }
                else
                {

                    // 2) Resolve user & school
                    var userRes = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                    var schoolId = userRes?.Data?.SchoolId ?? 0;

                    if (schoolId > 0)
                    {
                        // 3) Pull notification controls (safe)
                        List<NotificationControlDto> notificationControls;
                        try
                        {
                            notificationControls = await _smsApiClient.GetNotificationControlBySchoolAsync(schoolId)
                                                  ?? new List<NotificationControlDto>();
                        }
                        catch
                        {
                            notificationControls = new List<NotificationControlDto>(); // do not block inserts when SMS API is down
                        }

                        // 4) Check whether leave notifications are enabled (null-safe)
                        bool isLeaveNotificationEnabled =
                            notificationControls.Any(n =>
                                n != null &&
                                n.notificationEnable == true &&
                                n.hrmsadminnotify == true &&
                                !string.IsNullOrWhiteSpace(n.notificationName) &&
                                n.notificationName.Equals("Leave Apply From Staff", StringComparison.OrdinalIgnoreCase) &&
                                n.hrmsadminchannels != null &&
                                n.hrmsadminchannels.Contains("Notification", StringComparer.OrdinalIgnoreCase)
                            );

                        // Compose message
                        var first = userRes?.Data?.FirstName ?? string.Empty;
                        var last = userRes?.Data?.LastName ?? string.Empty;
                        var employeeName = string.IsNullOrWhiteSpace($"{first} {last}".Trim()) ? "an employee" : $"{first} {last}".Trim();
                        var fromStr = dto.StartDate?.ToString("dd MMM") ?? "";
                        var toStr = (dto.EndDate ?? dto.StartDate)?.ToString("dd MMM") ?? fromStr;
                        var msg = $"New leave request applied by {employeeName} from {fromStr} to {toStr}.";

                        // 5) Persist in-app notification
                        //    NOTE: While testing, we still insert even if isLeaveNotificationEnabled == false.
                        //    If you want to enforce the flag strictly, wrap this in (if isLeaveNotificationEnabled) only.
                        await _notification.AddNotificationAsync(new Notification
                        {
                            Message = msg,
                            UserId = "HRMSAdmin",           // TODO: replace with actual admin id(s)
                            CreatedAt = DateTime.UtcNow,
                            IsRead = false
                        });
                    }
                    else
                    {
                        _logger.LogWarning("Could not resolve schoolId for user {UserId}; skipping notification check.", userId);
                    }

                }
            }
            catch (Exception ex)
            {
                // swallow notification failures (don’t break Apply)
                _logger.LogError(ex, "Failed to send leave application notification");
            }

            // 6) return created
            return CreatedAtAction(nameof(GetById), new { id = result.Data!.Id }, result);
        }
        [HttpPut("{id:int}/edit/{userId:guid}")]
        public async Task<ActionResult<Result<LeaveResponseDto>>> Edit(int id, Guid userId, LeaveRequestDto dto)
        {
            var updated = await _svc.UpdateAsync(id, userId, dto);
            if (!updated)
            {
                return NotFound(new Result<LeaveResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Leave not found or cannot be updated.",
                    StatusCode = "404"
                });
            }

            var updatedResult = await _svc.GetByIdAsync(id);
            if (!updatedResult.Success || updatedResult.Data is null)
            {
                // Defensive: service reported update succeeded but record fetch failed
                return NotFound(new Result<LeaveResponseDto>
                {
                    Success = false,
                    Data = null,
                    Message = "Leave not found after update.",
                    StatusCode = "404"
                });
            }

            return Ok(new Result<LeaveResponseDto>
            {
                Success = true,
                Data = updatedResult.Data,
                Message = "Leave updated successfully.",
                StatusCode = "200"
            });
        }

        [HttpPost("{id:int}/cancel")]
        public async Task<ActionResult<Result<LeaveResponseDto>>> RequestCancel(int id)
        {
            var rowResult = await _svc.GetByIdAsync(id);
            if (!rowResult.Success || rowResult.Data?.UserId == null)
                return NotFound(new Result<LeaveResponseDto> 
                { 
                    Success = false, 
                    Message = "Leave not found.", 
                    StatusCode = "404" 
                });

            var ok = await _svc.RequestCancelAsync(id, rowResult.Data.UserId.Value);
            if (!ok)
                return NotFound(new Result<LeaveResponseDto> 
                { 
                    Success = false, 
                    Message = "Leave not found or cannot be cancelled.", 
                    StatusCode = "404" 
                });

            var refreshedResult = await _svc.GetByIdAsync(id);
            return Ok(new Result<LeaveResponseDto> 
            { 
                Success = true, 
                Message = "Leave cancelled successfully.", 
                Data = refreshedResult.Data, 
                StatusCode = "200" 
            });
        }

        [HttpPost("{id:int}/decision/{approverId:guid}")]
        //[Authorize(Roles = "Admin,Manager")]
        //public async Task<IActionResult> Decide(int id, Guid approverId, LeaveDecisionDto dto) =>
        //    await _svc.DecideAsync(id, approverId, dto) ? NoContent() : NotFound();
        public async Task<IActionResult> Decide(int id, Guid approverId, LeaveDecisionDto dto)
        {
            // Attempt the operation
            var ok = await _svc.DecideAsync(id, approverId, dto);
            if (ok) return NoContent();

            // If service returned false, try to surface a user-friendly validation for revert attempts
            // (manager-side already performs the check; admin UI was getting a plain 404).
            if (dto?.Revert == true)
            {
                try
                {
                    var leaveRes = await _svc.GetByIdAsync(id);
                    if (leaveRes?.Success == true && leaveRes.Data != null)
                    {
                        var start = leaveRes.Data.StartDate?.Date;
                        if (start.HasValue && start.Value <= DateTime.Today)
                        {
                            // Match manager-side behaviour: return 409 with the same friendly message.
                            return StatusCode(StatusCodes.Status409Conflict, new { message = "The leave date is today or has passed, so it cannot be reverted." });
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Decision endpoint: failed to fetch leave {LeaveId} to determine revert reason", id);
                    // fall through to generic NotFound below
                }
            }

            // Fallback: keep existing behaviour for other failure cases
            return NotFound();
        }

       

        [HttpGet("balance/{userId:guid}")]
        public async Task<ActionResult<IEnumerable<LeaveBalanceDto>>> GetLeaveBalance(Guid userId)
        {
            var balances = await _svc.GetLeaveBalancesAsync(userId);
            if (balances == null)
            {
                // user not found (service checked external SMS user store)
                return NotFound();
            }

            return Ok(balances);
        }
        //[HttpGet("balance-table")]
        //public async Task<ActionResult<IEnumerable<LeaveBalanceRowDto>>> GetLeaveBalanceTable()
        //    => Ok(await _svc.GetLeaveBalanceRowsAsync());
        [HttpGet("summary/{userId:guid}")]
        public async Task<ActionResult<LeaveSummaryDto>> GetLeaveSummary(Guid userId)
            => Ok(await _svc.GetLeaveSummaryAsync(userId));

        [HttpGet("balance-table-details")]
        public async Task<ActionResult<object>> GetLeaveBalanceTableDetails(
            [FromQuery] Guid userId)
        {
            var result = await _svc.GetLeaveBalanceTableCustomAsync(userId);
            return Ok(result);
        }

        // NEW: Manager-specific endpoints

        /// <summary>
        /// Get pending leave applications for team members reporting to the manager
        /// </summary>
        [HttpGet("manager/{managerId:guid}/pending")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Manager,Admin")]
        public async Task<ActionResult<IEnumerable<LeaveResponseDto>>> GetPendingLeavesForManager(Guid managerId)
        {
            try
            {
                var pendingLeaves = await _svc.GetPendingLeavesForManagerAsync(managerId);
                return Ok(pendingLeaves);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "An error occurred while fetching pending leaves.", error = ex.Message });
            }
        }

        /// <summary>
        /// Get all leave applications for team members reporting to the manager
        /// </summary>
        [HttpGet("manager/{managerId:guid}/team")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Manager,Admin")]
        public async Task<ActionResult<IEnumerable<LeaveResponseDto>>> GetTeamLeaves(Guid managerId)
        {
            try
            {
                var teamLeaves = await _svc.GetTeamLeavesAsync(managerId);
                return Ok(teamLeaves);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "An error occurred while fetching team leaves.", error = ex.Message });
            }
        }

        /// <summary>
        /// Approve a leave application by manager
        /// </summary>
        [HttpPost("manager/{managerId:guid}/approve/{leaveId:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Manager,Admin")]
        public async Task<ActionResult<Result<bool>>> ApproveLeave(
            Guid managerId,
            int leaveId,
            [FromBody] ManagerLeaveDecisionDto dto)
        {
            if (!dto.Approve)
            {
                return BadRequest(new Result<bool>
                {
                    Success = false,
                    Message = "Use the reject endpoint to reject leave applications.",
                    StatusCode = "400",
                    Data = false
                });
            }

            var result = await _svc.ApproveLeaveAsync(leaveId, managerId, dto.Comment);
            return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
        }

        /// <summary>
        /// Reject a leave application by manager
        /// </summary>
        [HttpPost("manager/{managerId:guid}/reject/{leaveId:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Manager,Admin")]
        public async Task<ActionResult<Result<bool>>> RejectLeave(
            Guid managerId,
            int leaveId,
            [FromBody] ManagerLeaveDecisionDto dto)
        {
            if (dto.Approve)
            {
                return BadRequest(new Result<bool>
                {
                    Success = false,
                    Message = "Use the approve endpoint to approve leave applications.",
                    StatusCode = "400",
                    Data = false
                });
            }

            if (string.IsNullOrWhiteSpace(dto.RejectionReason))
            {
                return BadRequest(new Result<bool>
                {
                    Success = false,
                    Message = "Rejection reason is required.",
                    StatusCode = "400",
                    Data = false
                });
            }

            var result = await _svc.RejectLeaveAsync(leaveId, managerId, dto.RejectionReason);
            return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
        }
        [HttpPost("manager/{leaveId:int}/revert")]
        public async Task<IActionResult> ManagerRevert(int leaveId, [FromQuery] Guid managerId, [FromBody] string? comment)
        {
            var res = await _svc.ManagerRevertLeaveAsync(leaveId, managerId, comment);
            if (!res.Success) return StatusCode(int.Parse(res.StatusCode), res);
            return Ok(res);
        }

        [HttpGet("export-all")]
        public async Task<IActionResult> ExportAll(int schoolId)
        {
            var bytes = await _svc.ExportAllLeavesToCsvAsync(schoolId);
            return File(bytes, "text/csv", "leaves.csv");
        }

       

    }
}
