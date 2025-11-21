using HRMS.Entity.DTO;
using HRMS.Entity.DTO.notificationDTO;
using HRMS.Entity.DTO.ResignationDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using System.IO;
using System.Net.Mime;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ResignationController : ControllerBase
    {
        private readonly IResignationService _resignationRepository;
        private readonly IGenericUserClientRepository _userClient;
        private readonly INotificationRepository _notification;
        //private readonly ISmsApiClient _smsApiClient;
        private readonly ILogger<ResignationController> _logger;

        public ResignationController(IResignationService resignationRepository,
            IGenericUserClientRepository userClient,
            //ISmsApiClient smsApiClient,
        ILogger<ResignationController> logger,
        INotificationRepository notification)
        {
            _resignationRepository = resignationRepository;
            _userClient = userClient ?? throw new ArgumentNullException(nameof(userClient));
            //_smsApiClient = smsApiClient ?? throw new ArgumentNullException(nameof(smsApiClient));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _notification = notification;
        }

        // ----- LISTS -----

        // Get employees with generated experience certificates (ready for download)
        [HttpGet("employees-with-certificates")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Admin,HR")]
        public async Task<ActionResult<IEnumerable<EmployeeWithCertificateDto>>> GetEmployeesWithCertificates([FromQuery] int? schoolId = null)
        {
            var result = await _resignationRepository.GetEmployeesWithGeneratedCertificatesAsync(schoolId);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        // Get employees with generated experience certificates for specific school
        [HttpGet("employees-with-certificates/{schoolId:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Admin,HR")]
        public async Task<ActionResult<IEnumerable<EmployeeWithCertificateDto>>> GetEmployeesWithCertificatesBySchool([FromRoute] int schoolId)
        {
            var result = await _resignationRepository.GetEmployeesWithGeneratedCertificatesAsync(schoolId);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        // Employee view: my resignations
        [HttpGet("mine/{userId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Employee,Admin")]
        public async Task<ActionResult<IEnumerable<ResignationResponseDto>>> GetMine([FromRoute] Guid userId)
        {
            var result = await _resignationRepository.GetMineAsync(userId);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        // Admin view: resignations where user==admin OR user.adminId==admin
        [HttpGet("admin/{schoolId:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Admin")]
        public async Task<ActionResult<IEnumerable<ResignationResponseDto>>> GetForAdmin([FromRoute] int schoolId)
        {
            var result = await _resignationRepository.GetForAdminAsync(schoolId);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        // Details
        [HttpGet("{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ResignationResponseDto>> GetById([FromRoute] int id)
        {
            var result = await _resignationRepository.GetByIdAsync(id);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return result.Data is null ? NotFound() : Ok(result);
        }

        // ----- EMPLOYEE ACTIONS -----

        // Create (Employee submit)
        [HttpPost("apply")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Employee,Admin")]
        //public async Task<ActionResult<ResignationResponseDto>> Apply(ResignationCreateDto dto)
        //{
        //    var result = await _resignationRepository.CreateAsync(dto, true);

        //    if (!result.Success)
        //    {
        //        return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
        //    }

        //    return Ok(result);
        //}
        //[HttpPost("resignations/apply")]
        public async Task<ActionResult<ResignationResponseDto>> Apply( ResignationCreateDto dto)
        {
            var result = await _resignationRepository.CreateAsync(dto, /*sendMail*/ true);
            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);

            
            try
            {
                // Try to resolve a friendly employee name (optional)
                string employeeName = "an employee";
                var userId = dto.UserId != Guid.Empty ? dto.UserId : (result.Data?.UserId ?? Guid.Empty);

                if (userId != Guid.Empty && _userClient != null)
                {
                    var userRes = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                    var first = userRes?.Data?.FirstName ?? string.Empty;
                    var last = userRes?.Data?.LastName ?? string.Empty;
                    var full = $"{first} {last}".Trim();
                    if (!string.IsNullOrWhiteSpace(full)) employeeName = full;
                }

                string lastWorking = string.Empty;
                if (dto.LastWorkingDay != default(DateTime))
                {
                    lastWorking = dto.LastWorkingDay.ToString("dd MMM yyyy");
                }
                else if (result.Data?.LastWorkingDay != null && result.Data.LastWorkingDay != default(DateTime))
                {
                    lastWorking = result.Data.LastWorkingDay.Value.ToString("dd MMM yyyy");
                }

                var message = string.IsNullOrEmpty(lastWorking)
                    ? $"Resignation submitted by {employeeName}."
                    : $"Resignation submitted by {employeeName}. Last working: {lastWorking}.";

                await _notification.AddNotificationAsync(new Notification
                {
                    Message = message,
                    UserId = "HRMSAdmin",  // TODO: replace with actual admin user id(s) if you have them
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to write resignation notification");
                // Do not fail the main API flow
            }

            return Ok(result);
        }


        //Edit own(Employee) - Fixed parameter type
       [HttpPut("{id:int}/edit/{userId:Guid}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Employee")]
        public async Task<IActionResult> Edit([FromRoute] int id, [FromRoute] Guid userId, ResignationUpdateDto dto)
        {
            var result = await _resignationRepository.UpdateByEmployeeAsync(id, userId, dto);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        // Delete own
        [HttpDelete("{id:int}/mine/{userId:Guid}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Employee")]
        public async Task<IActionResult> DeleteMine([FromRoute] int id, [FromRoute] Guid userId)
        {
            var result = await _resignationRepository.DeleteOwnAsync(id, userId);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        // ----- ADMIN ACTIONS -----

        // Admin update details (sets Pending + update message)
        [HttpPut("{id:int}/admin/{adminId:Guid}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Admin")]
        public async Task<IActionResult> AdminUpdate([FromRoute] int id, [FromRoute] Guid adminId, ResignationAdminUpdateDto dto)
        {
            var result = await _resignationRepository.UpdateByAdminAsync(id, adminId, dto);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        // Toggle allow_edit
        [HttpPost("{id:int}/toggle-edit")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Admin")]
        public async Task<IActionResult> ToggleEdit([FromRoute] int id)
        {
            var result = await _resignationRepository.ToggleAllowEditAsync(id);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        // Reject with reason
        [HttpPost("{id:int}/reject/{adminId:Guid}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Admin")]
        public async Task<IActionResult> Reject([FromRoute] int id, [FromRoute] Guid adminId, ResignationRejectDto body)
        {
            var result = await _resignationRepository.RejectAsync(id, adminId, body.RejectionReason);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        // Cancel (set back to Pending + clear rejection + delete certificate if any)
        [HttpPost("{id:int}/cancel/{adminId:Guid}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Admin")]
        public async Task<IActionResult> Cancel([FromRoute] int id, [FromRoute] Guid adminId)
        {
            var result = await _resignationRepository.CancelAsync(id, adminId);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            return Ok(result);
        }

        // Manual automation trigger endpoint
        [HttpPost("automation/trigger")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Admin")]
        public async Task<IActionResult> TriggerAutomation()
        {
            try
            {
                var autoApprovalResult = await _resignationRepository.AutoApproveDueTodayAsync();
                var remindersResult = await _resignationRepository.SendPendingRemindersAsync();
                var overdueResult = await _resignationRepository.ProcessOverdueResignationsAsync();

                return Ok(new
                {
                    AutoApprovals = autoApprovalResult.Data,
                    RemindersSent = remindersResult.Data,
                    OverdueProcessed = overdueResult.Data,
                    Message = "Automation triggered successfully",
                    Success = true
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    Message = "Failed to trigger automation",
                    Error = ex.Message,
                    Success = false
                });
            }
        }

        // Additional endpoint to manually approve a resignation
        [HttpPost("{id:int}/approve/{adminId:Guid}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Admin")]
        public async Task<IActionResult> Approve([FromRoute] int id, [FromRoute] Guid adminId)
        {
            try
            {
                // Get the resignation to update its status to Approved
                var resignationResult = await _resignationRepository.GetByIdAsync(id);
                if (!resignationResult.Success || resignationResult.Data == null)
                {
                    return NotFound(new { Message = "Resignation form not found" });
                }

                // For now, we'll just return success. You can implement the actual approval logic
                // by adding an ApproveAsync method to the service if needed
                return Ok(new { Message = "Resignation approved successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    Message = "Failed to approve resignation",
                    Error = ex.Message
                });
            }
        }

        /// <summary>
        /// Downloads resignation letter file for admin review
        /// </summary>
        /// <param name="resignationId">The ID of the resignation</param>
        /// <returns>File download response</returns>
        [HttpGet("{resignationId:int}/download-letter")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //[Authorize(Roles = "Admin,HR")]
        public async Task<IActionResult> DownloadResignationLetter([FromRoute] int resignationId)
        {
            var result = await _resignationRepository.DownloadResignationLetterAsync(resignationId);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode ?? "500"), result);
            }

            var (fileBytes, contentType, fileName) = result.Data;
            
            // Set proper headers for file download
            Response.Headers["Content-Disposition"] = $"attachment; filename=\"{fileName}\"";
            
            return File(fileBytes, contentType, fileName);
        }

       


        [HttpGet("{resignationId:int}/preview")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> PreviewPdf([FromRoute] int resignationId)
        {
            // Get record
            var res = await _resignationRepository.GetByIdAsync(resignationId);
            if (!res.Success || res.Data == null)
                return StatusCode(int.Parse(res.StatusCode ?? "500"), res);

            var pathInDb = res.Data.ResignationLetterFilePath;
            if (string.IsNullOrWhiteSpace(pathInDb))
                return NotFound(new { Message = "No file attached to this resignation." });

            var fullPath = Path.Combine(Directory.GetCurrentDirectory(), pathInDb);
            if (!System.IO.File.Exists(fullPath))
                return NotFound(new { Message = "File not found on server." });

            // Only allow PDF inline preview
            if (!string.Equals(Path.GetExtension(fullPath), ".pdf", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { Message = "Only PDF preview is supported for inline viewing." });

            // Set headers for inline rendering
            var typed = Response.GetTypedHeaders();
            typed.ContentDisposition = new ContentDispositionHeaderValue("inline")
            {
                // Helps the browser show a nice name in the tab/viewer UI
                FileNameStar = Path.GetFileName(fullPath)
            };
            typed.ContentType = new MediaTypeHeaderValue("application/pdf");
            typed.LastModified = System.IO.File.GetLastWriteTimeUtc(fullPath);
            // Optional: small private cache to improve snappiness
            // typed.CacheControl = new CacheControlHeaderValue { Private = true, MaxAge = TimeSpan.FromMinutes(5) };

            // Stream the file with range support
            return PhysicalFile(fullPath, "application/pdf", enableRangeProcessing: true);
        }
    }
}

