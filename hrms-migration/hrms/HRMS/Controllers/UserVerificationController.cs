using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HRMS.Entity.DTO.UserVerifyDTO;
using HRMS.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UserVerificationController : ControllerBase
    {
        private readonly IUserVerificationRepository _userVerificationRepository;

        public UserVerificationController(IUserVerificationRepository userVerificationRepository)
        {
            _userVerificationRepository = userVerificationRepository;
        }

        [HttpPost("verify/{schoolId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> VerifyFieldsV2(
            [FromRoute] int schoolId,
            [FromBody] List<VerifyFieldDto> batches,
            CancellationToken cancellationToken)
        {
            if (batches == null || batches.Count == 0)
                return BadRequest(new { success = false, message = "No verification data provided" });

            // if (!Guid.TryParse(User?.Identity?.Name, out var adminId))
            //     return BadRequest(new { success = false, message = "Invalid admin ID" });
            // var adminId = Guid.Parse(User?.Identity?.Name ?? throw new InvalidOperationException("User identity is null"));
            var adminId = Guid.NewGuid(); //TODO implement proper admin Id after jwt implementation

            var flattenedVerifications = batches
                .Where(b => b.FieldName != null && b.FieldName.Count > 0)
                .SelectMany(b => b.FieldName
                    .Where(fn => !string.IsNullOrWhiteSpace(fn))
                    .Select(fn => new VerifyFieldDto
                    {
                        UserId = b.UserId,
                        FieldName = new List<string> { fn.Trim() },
                        IsVerified = b.IsVerified
                    }))
                .GroupBy(v => new { v.UserId, FieldName = v.FieldName[0].ToLowerInvariant() })
                .Select(g => g.First())
                .ToList();

            if (flattenedVerifications.Count == 0)
                return BadRequest(new { success = false, message = "No valid verification data after processing" });

            var result = await _userVerificationRepository.VerifyUserDetailsAsync(schoolId, flattenedVerifications, adminId, cancellationToken);

            if (!result.Success)
            {
                var statusCode = int.TryParse(result.StatusCode, out var code) ? code : 500;
                return StatusCode(statusCode, result);
            }

            return Ok(result);
        }


        [HttpGet("get-users-verification-details/{schoolId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetVerifyFields(int schoolId, CancellationToken cancellationToken)
        {
            var result = await _userVerificationRepository.GetUserVerificationDetailsAsync(schoolId, cancellationToken);

            if (!result.Success)
            {
                return StatusCode(int.Parse(result.StatusCode), result);
            }

            return Ok(result);
        }


        [HttpPost("notify-missing-profile-data")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> NotifyMissingProfileData([FromBody] NotifyMissingInfoRequest request, CancellationToken cancellationToken)
        {
            var adminId = User?.Identity?.Name ?? "0";

            var result = await _userVerificationRepository.NotifyUsersWithMissingProfileDataAsync(request, adminId, cancellationToken);

            if (!result.Success)
                return StatusCode(int.Parse(result.StatusCode), result);

            return Ok(result);
        }
    }
}