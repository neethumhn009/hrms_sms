using System.Net.Mime;
using HRMS.Entity.Common.Enum;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Services.Common.Constant;
using Microsoft.AspNetCore.Mvc;
using HRMS.Services.Common.Behaviors;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Produces(MediaTypeNames.Application.Json)]
    public class CompanyRulesController : ControllerBase
    {
        private readonly ICompanyRuleInterface _companyRuleInterface;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<CompanyRulesController> _logger;

        public CompanyRulesController(
            ICompanyRuleInterface companyRuleInterface,
            IGenericUserClientRepository userClient,
            ILogger<CompanyRulesController> logger)
        {
            _companyRuleInterface = companyRuleInterface;
            _userClient = userClient;
            _logger = logger;
        }


        // +++ inside CompanyRulesController.cs +++

        // 1) include radio flags in the response dto
        private static CompanyRulesDto ToDto(CompanyRules r) => new CompanyRulesDto
        {
            Id = r.Id,
            SchoolId = r.SchoolId,
            AdminId = r.AdminId,
            LeaveName = r.LeaveName,
            Description = r.Description,

            Days = r.Days,
            MaximumLeavesAllowedInMonth = r.MaximumLeavesAllowedInMonth,
            ContinuousLeavesAllowed = r.ContinuousLeavesAllowed,

            WeekendsBWLeave = r.WeekendsBWLeave ?? false,
            HolidaysBWLeave = r.HolidaysBWLeave ?? false,

            CreditableAccrual = r.CreditableAccrual,
            AccrualFrequency = r.AccrualFrequency,
            AccrualPeriod = r.AccrualPeriod,

            CarryForwardEnabled = r.CarryForwardEnabled,
            ApplyLeavesForNextYearTill = r.ApplyLeavesForNextYearTill,
            AllowedUnderProbation = r.AllowedUnderProbation,
            AllowedUnderNoticePeriod = r.AllowedUnderNoticePeriod,

            LeaveEncashEnabled = r.LeaveEncashEnabled,
            AllLeaveEncashable = r.AllLeaveEncashable,
            MaxLeaveEncashable = r.MaxLeaveEncashable,

            // NEW: expose the radio selections
            DutyLeave = r.DutyLeave,
            LossOfPay = r.LossOfPay,
            CompensatoryLeave = r.CompensatoryLeave,
            CompensatoryPoint = r.CompensatoryPoint,
        };

        // 2) normalize helper for Loss Of Pay
        private static void NormalizeForLossOfPay(CompanyRules entity)
        {
            if (entity.LossOfPay == true)
            {
                entity.Days = 365;
                entity.WeekendsBWLeave = false;
                entity.HolidaysBWLeave = false;

                entity.CreditableAccrual = true;
                entity.AccrualFrequency = AccrualFrequency.Monthly;
                entity.AccrualPeriod = AccrualPeriod.Start;

                // Optional but harmless: these features don’t make sense for LOP anyway
                //entity.MaximumLeavesAllowedInMonth = null;
                //entity.ContinuousLeavesAllowed = null;
            }
        }
        private static void ApplyDto(CompanyRulesCreateDto dto, CompanyRules entity)
        {
            entity.SchoolId = dto.SchoolId;
            entity.AdminId = dto.AdminId;
            entity.LeaveName = dto.LeaveName;
            entity.Description = dto.Description;
            entity.Days = dto.Days;

            entity.CreditableAccrual = dto.CreditableAccrual;
            entity.AccrualFrequency = dto.AccrualFrequency;
            entity.AccrualPeriod = dto.AccrualPeriod;

            entity.CarryForwardEnabled = dto.CarryForwardEnabled;
            entity.ApplyLeavesForNextYearTill = dto.ApplyLeavesForNextYearTill;
            entity.MaximumLeavesAllowedInMonth = dto.MaximumLeavesAllowedInMonth;
            entity.ContinuousLeavesAllowed = dto.ContinuousLeavesAllowed;

            entity.AllowedUnderProbation = dto.AllowedUnderProbation;
            entity.AllowedUnderNoticePeriod = dto.AllowedUnderNoticePeriod;

            entity.WeekendsBWLeave = dto.WeekendsBWLeave;
            entity.HolidaysBWLeave = dto.HolidaysBWLeave;

            entity.MaxLeaveEncashable = dto.MaxLeaveEncashable;
            entity.LeaveEncashEnabled = dto.LeaveEncashEnabled;
            entity.AllLeaveEncashable = dto.AllLeaveEncashable;

            // NEW: map the 3 radio booleans
            entity.DutyLeave = dto.DutyLeave;
            entity.LossOfPay = dto.LossOfPay;
            entity.CompensatoryLeave = dto.CompensatoryLeave;
            entity.CompensatoryPoint = dto.CompensatoryPoint;
            // NEW: enforce Loss Of Pay invariants
            NormalizeForLossOfPay(entity);
        }

        // 4) APPLY on create path
        private static CompanyRules FromCreateDto(CompanyRulesCreateDto dto) => new CompanyRules
        {
            SchoolId = dto.SchoolId,
            AdminId = dto.AdminId,
            LeaveName = dto.LeaveName,
            Description = dto.Description,
            Days = dto.Days,

            CreditableAccrual = dto.CreditableAccrual,
            AccrualFrequency = dto.AccrualFrequency,
            AccrualPeriod = dto.AccrualPeriod,

            CarryForwardEnabled = dto.CarryForwardEnabled,
            ApplyLeavesForNextYearTill = dto.ApplyLeavesForNextYearTill,
            MaximumLeavesAllowedInMonth = dto.MaximumLeavesAllowedInMonth,
            ContinuousLeavesAllowed = dto.ContinuousLeavesAllowed,

            AllowedUnderProbation = dto.AllowedUnderProbation,
            AllowedUnderNoticePeriod = dto.AllowedUnderNoticePeriod,

            WeekendsBWLeave = dto.WeekendsBWLeave,
            HolidaysBWLeave = dto.HolidaysBWLeave,

            MaxLeaveEncashable = dto.MaxLeaveEncashable,
            LeaveEncashEnabled = dto.LeaveEncashEnabled,
            AllLeaveEncashable = dto.AllLeaveEncashable,

            // NEW:
            DutyLeave = dto.DutyLeave,
            LossOfPay = dto.LossOfPay,
            CompensatoryLeave = dto.CompensatoryLeave,
            CompensatoryPoint = dto.CompensatoryPoint,
        };



        // GET: api/CompanyRules
        [HttpGet("Rules/{schoolId:int}")]
        public async Task<ActionResult<Result<IEnumerable<CompanyRulesDto>>>> GetAll([FromRoute] int schoolId, CancellationToken ct)
        {
            var rules = await _companyRuleInterface.GetAllAsync(schoolId);
            var rulesDto = rules.Select(r => ToDto(r)).ToList();

            return Ok(new Result<IEnumerable<CompanyRulesDto>>
            {
                Success = true,
                Data = rulesDto,
                Message = "OK",
                StatusCode = "200"
            });
        }


        [HttpGet("{id:int}")]
        public async Task<ActionResult<Result<CompanyRulesDto>>> GetById(int id, CancellationToken ct)
        {
            var r = await _companyRuleInterface.GetByIdAsync(id);
            if (r == null)
                return NotFound(new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = "Rule not found.",
                    StatusCode = "404"
                });

            return Ok(new Result<CompanyRulesDto>
            {
                Success = true,
                Data = ToDto(r),
                Message = "OK",
                StatusCode = "200"
            });
        }


        [HttpPost]
        public async Task<ActionResult<Result<CompanyRulesDto>>> Create([FromBody] CompanyRulesCreateDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid)
                return BadRequest(new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = "Validation failed.",
                    StatusCode = "400"
                });

            // Admin validation (unchanged)
            var adminValidation = await ValidateHrmsAdminAsync(dto.AdminId);
            if (!adminValidation.Ok)
                return StatusCode(adminValidation.StatusCode, new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = adminValidation.Message,
                    StatusCode = adminValidation.StatusCode.ToString()
                });

            // Validate that only one of the three boolean fields is true at a time
            int trueCount = (dto.DutyLeave == true ? 1 : 0) +
                            (dto.LossOfPay == true ? 1 : 0) +
                            (dto.CompensatoryLeave == true ? 1 : 0);

            if (trueCount > 1)
            {
                return BadRequest(new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = "Only one of DutyLeave, LossOfPay, or CompensatoryLeave can be true at a time.",
                    StatusCode = "400"
                });
            }

            // Reset CompensatoryPoint if CompensatoryLeave is not true
            if (dto.CompensatoryLeave != true)
            {
                dto.CompensatoryPoint = null;
            }

            if (dto.CompensatoryLeave == true)
            {

                if (dto.Days > 0)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "Day cannot be more than 0 for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }
                if (dto.WeekendsBWLeave == true)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "weekendsBetweenLeave cannot be counted for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }
                if (dto.HolidaysBWLeave == true)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "Holidays between Leave cannot be counted for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }
                if (dto.CreditableAccrual)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "Creditable Accrual cannot be true for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }
                if (dto.AccrualFrequency > 0)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "Accrual Frequency must be 0 for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }
                if (dto.AccrualPeriod > 0)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "Accrual Period must be 0 for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }

                if (dto.CompensatoryPoint <= 0)
                {
                    dto.CompensatoryPoint = 1.0m;
                }
            }

            var entity = FromCreateDto(dto);
            NormalizeForLossOfPay(entity);

            try
            {
                await _companyRuleInterface.AddAsync(entity);

                var created = ToDto(entity);   // contains generated Id
                return CreatedAtAction(nameof(GetById), new { id = entity.Id }, new Result<CompanyRulesDto>
                {
                    Success = true,
                    Data = created,
                    Message = "Rule created.",
                    StatusCode = "201"
                });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Create rule validation failed.");
                return BadRequest(new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = ex.Message,
                    StatusCode = "400"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Create rule failed.");
                return StatusCode(500, new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = "Unexpected error.",
                    StatusCode = "500"
                });
            }
        }



        [HttpPut("{id:int}")]
        public async Task<ActionResult<Result<CompanyRulesDto>>> Update(int id, [FromBody] CompanyRulesCreateDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid)
                return BadRequest(new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = "Validation failed.",
                    StatusCode = "400"
                });

            var entity = await _companyRuleInterface.GetByIdAsync(id);
            if (entity == null)
                return NotFound(new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = "Rule not found.",
                    StatusCode = "404"
                });

            var adminValidation = await ValidateHrmsAdminAsync(dto.AdminId);
            if (!adminValidation.Ok)
                return StatusCode(adminValidation.StatusCode, new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = adminValidation.Message,
                    StatusCode = adminValidation.StatusCode.ToString()
                });

            // Validate that only one of the three boolean fields is true at a time
            int trueCount = (dto.DutyLeave == true ? 1 : 0) +
                            (dto.LossOfPay == true ? 1 : 0) +
                            (dto.CompensatoryLeave == true ? 1 : 0);

            if (trueCount > 1)
            {
                return BadRequest(new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = "Only one of DutyLeave, LossOfPay, or CompensatoryLeave can be true at a time.",
                    StatusCode = "400"
                });
            }

            // Reset CompensatoryPoint if CompensatoryLeave is not true
            if (dto.CompensatoryLeave != true)
            {
                dto.CompensatoryPoint = null;
            }

            if (dto.CompensatoryLeave == true)
            {

                if (dto.Days > 0)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "Day cannot be more than 0 for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }
                if (dto.WeekendsBWLeave == true)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "Weekends cannot be counted for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }
                if (dto.HolidaysBWLeave == true)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "Holidays cannot be counted for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }
                if (dto.CreditableAccrual)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "Creditable Accrual cannot be true for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }
                if (dto.AccrualFrequency > 0)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "Accrual Frequency must be 0 for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }
                if (dto.AccrualPeriod > 0)
                {
                    return BadRequest(new Result<CompanyRulesDto>
                    {
                        Success = false,
                        Message = "Accrual Period must be 0 for Compensatory Leave.",
                        StatusCode = "400"
                    });
                }
                if (dto.CompensatoryPoint <= 0)
                {
                    dto.CompensatoryPoint = 1.0m;
                }
            }


            ApplyDto(dto, entity);

            try
            {
                await _companyRuleInterface.UpdateAsync(entity);
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Update rule validation failed for {RuleId}", id);
                return BadRequest(new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = ex.Message,
                    StatusCode = "400"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Update rule failed for {RuleId}", id);
                return StatusCode(500, new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = "Unexpected error.",
                    StatusCode = "500"
                });
            }

            var updated = await _companyRuleInterface.GetByIdAsync(id);
            if (updated == null)
                return NotFound(new Result<CompanyRulesDto>
                {
                    Success = false,
                    Message = "Rule not found after update.",
                    StatusCode = "404"
                });

            return Ok(new Result<CompanyRulesDto>
            {
                Success = true,
                Data = ToDto(updated),
                Message = "Rule updated.",
                StatusCode = "200"
            });
        }


        [HttpDelete("{id:int}")]
        public async Task<ActionResult<Result<object>>> Delete(int id, int schoolId, CancellationToken ct)
        {
            var entity = await _companyRuleInterface.GetByIdAsync(id);
            if (entity == null)
                return NotFound(new Result<object>
                {
                    Success = false,
                    Message = "Rule not found.",
                    StatusCode = "404"
                });

            try
            {
                await _companyRuleInterface.DeleteAsync(id, schoolId);
                return Ok(new Result<object>
                {
                    Success = true,
                    Data = new { id },
                    Message = $"Company Rule with ID {id} deleted successfully.",
                    StatusCode = "200"
                });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "Delete prevented for CompanyRule {RuleId} (schoolId={SchoolId})", id, schoolId);
                return Conflict(new Result<object>
                {
                    Success = false,
                    Message = ex.Message,
                    StatusCode = "409"
                });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Delete validation failed for CompanyRule {RuleId} (schoolId={SchoolId})", id, schoolId);
                return BadRequest(new Result<object>
                {
                    Success = false,
                    Message = ex.Message,
                    StatusCode = "400"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Delete rule failed for {RuleId}", id);
                return StatusCode(500, new Result<object>
                {
                    Success = false,
                    Message = "Unexpected error.",
                    StatusCode = "500"
                });
            }
        }


        [HttpPost("{id:int}/validate-leave")]
        public async Task<ActionResult<Result<LeaveValidationResultDto>>> ValidateLeave(int id, [FromBody] LeaveValidationRequestDto request, CancellationToken ct)
        {
            if (id != request.RuleId)
                return BadRequest(new Result<LeaveValidationResultDto>
                {
                    Success = false,
                    Message = "Route id and body id mismatch.",
                    StatusCode = "400"
                });

            var result = await _companyRuleInterface.ValidateAndComputeLeaveAsync(request, ct);

            // Pass through the status code in the HTTP response, but keep your wrapper intact.
            var http = int.TryParse(result.StatusCode, out var sc) ? sc : 200;
            return StatusCode(http, result);
        }

        /* ----------------------- helpers ----------------------- */



        // Validate admin user exists in SMS and is hrms_admin or super_admin
        private async Task<(bool Ok, string Message, int StatusCode)> ValidateHrmsAdminAsync(Guid adminId)
        {
            try
            {
                var res = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{adminId}");
                if (res is null || !res.Success || res.Data is null)
                    return (false, "Admin user not found in SMS.", 404);

                var roles = res.Data.Roles ?? new List<string>();
                var isAdmin = roles.Any(r => string.Equals(r, "hrms_admin", StringComparison.OrdinalIgnoreCase)
                                          || string.Equals(r, "it_head", StringComparison.OrdinalIgnoreCase)
                                          || string.Equals(r, "super_admin", StringComparison.OrdinalIgnoreCase));
                if (!isAdmin)
                    return (false, "Only hrms_admin users are allowed to perform this action.", 403);

                return (true, string.Empty, 200);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch admin details from SMS for {AdminId}", adminId);
                return (false, "Failed to validate admin user from SMS.", 502);
            }
        }

    }
}
