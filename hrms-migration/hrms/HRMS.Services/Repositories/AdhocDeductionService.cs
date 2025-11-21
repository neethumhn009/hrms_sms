using HRMS.Entity.DTO.Adhoc;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Repositories
{
    public class AdhocDeductionService : IAdhocDeductionService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<AdhocDeductionService> _logger;
        private readonly IGenericUserClientRepository _userClient;

        public AdhocDeductionService(
        ApplicationDbContext db,
        ILogger<AdhocDeductionService> logger,
        IGenericUserClientRepository userClient)                 // NEW
        {
            _db = db;
            _logger = logger;
            _userClient = userClient;                                // NEW
        }
        private static AdhocComponentDto Map(AdhocDeduction e) => new()
        {
            Id = e.Id,
            AdminId = e.AdminId,
            SchoolId = e.SchoolId,
            ComponentName = e.ComponentName
        };

        private async Task<(bool Ok, string Message)> AssertHrmsAdminAsync(Guid? adminId, int? schoolId)
        {
            if (adminId is null || adminId == Guid.Empty)
                return (false, "AdminId is required.");

            var res = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{adminId}");
            if (res is null || !res.Success || res.Data is null)
                return (false, "Admin user not found in SMS.");

            var roles = res.Data.Roles ?? new List<string>();
            var isAdmin = roles.Any(r =>
                string.Equals(r, "super_admin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(r, "it_head", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(r, "hrms_admin", StringComparison.OrdinalIgnoreCase));

            if (!isAdmin)
                return (false, "Only hrms_admin users are allowed to perform this action.");

            if (schoolId.HasValue && res.Data.SchoolId != schoolId.Value)
                return (false, "Admin does not belong to the specified SchoolId.");

            return (true, "");
        }

        public async Task<Result<IEnumerable<AdhocComponentDto>>> GetBySchoolAsync(int schoolId)
        {
            _logger.LogInformation("AdhocDeduction.GetBySchool: {SchoolId}", schoolId);
            try
            {
                var list = await _db.AdhocDeductions
                    .AsNoTracking()
                    .Where(x => x.SchoolId == schoolId)
                    .OrderBy(x => x.ComponentName)
                    .ToListAsync();

                return new Result<IEnumerable<AdhocComponentDto>>
                {
                    Success = true,
                    Data = list.Select(Map).ToList(),
                    Message = "Deductions fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AdhocDeduction.GetBySchool failed for {SchoolId}", schoolId);
                return new Result<IEnumerable<AdhocComponentDto>>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to fetch deductions by school.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        public async Task<AdhocComponentDto?> GetByIdAsync(int id)
        {
            var e = await _db.AdhocDeductions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            return e is null ? null : Map(e);
        }

        public async Task<Result<AdhocComponentDto>> CreateAsync(AdhocComponentCreateDto dto)
        {
            _logger.LogInformation("AdhocDeduction.Create: admin={AdminId}, school={SchoolId}, name={Name}",
                dto.AdminId, dto.SchoolId, dto.ComponentName);

            try
            {
                var check = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId);
                if (!check.Ok)
                {
                    _logger.LogWarning("AdhocDeduction.Create blocked: {Reason}", check.Message);
                    return new Result<AdhocComponentDto>
                    {
                        Success = false,
                        Message = check.Message,
                        StatusCode = "403",
                        Errors = new List<Errors> { new() { ErrorMessage = check.Message } }
                    };
                }

                var exists = await _db.AdhocDeductions.AnyAsync(x =>
                    x.AdminId == dto.AdminId && x.SchoolId == dto.SchoolId && x.ComponentName == dto.ComponentName);

                if (exists)
                {
                    const string msg = "Component with same name already exists for this school/admin.";
                    _logger.LogWarning("AdhocDeduction.Create duplicate: {Name} school={SchoolId}", dto.ComponentName, dto.SchoolId);
                    return new Result<AdhocComponentDto>
                    {
                        Success = false,
                        Message = msg,
                        StatusCode = "409",
                        Errors = new List<Errors> { new() { ErrorMessage = msg } }
                    };
                }

                var entity = new AdhocDeduction
                {
                    AdminId = dto.AdminId,
                    SchoolId = dto.SchoolId,
                    ComponentName = dto.ComponentName
                };

                _db.AdhocDeductions.Add(entity);
                await _db.SaveChangesAsync();

                var data = Map(entity);
                _logger.LogInformation("AdhocDeduction.Create success: id={Id}", data.Id);

                return new Result<AdhocComponentDto>
                {
                    Success = true,
                    Data = data,
                    Message = "Adhoc deduction created",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AdhocDeduction.Create failed");
                return new Result<AdhocComponentDto>
                {
                    Success = false,
                    Message = "Failed to create adhoc deduction",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<AdhocComponentDto?>> UpdateAsync(int id, AdhocComponentUpdateDto dto)
        {
            _logger.LogInformation("AdhocDeduction.Update: id={Id}", id);

            try
            {
                var e = await _db.AdhocDeductions.FirstOrDefaultAsync(x => x.Id == id);
                if (e is null)
                {
                    return new Result<AdhocComponentDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Deduction component not found",
                        StatusCode = "404"
                    };
                }

                // Resolve effective adminId / schoolId for permission + uniqueness checks.
                // Since DTO uses non-nullable value types, we treat Guid.Empty/0 as "not provided".
                var effectiveAdminId = dto.AdminId != Guid.Empty ? dto.AdminId : e.AdminId;
                var effectiveSchoolId = dto.SchoolId > 0 ? dto.SchoolId : e.SchoolId;

                // Require a valid schoolId in the request (caller must always pass > 0)
                if (dto.SchoolId <= 0)
                {
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = "schoolId is required.",
                        StatusCode = "422"
                    };
                }

                // Enforce same-school updates only
                if (dto.SchoolId != e.SchoolId)
                {
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = "Mismatched SchoolId.",
                        StatusCode = "403"
                    };
                }

                // Permission check using effective values
                var check = await AssertHrmsAdminAsync(effectiveAdminId, effectiveSchoolId);
                if (!check.Ok)
                {
                    _logger.LogWarning("AdhocDeduction.Update blocked: {Reason}", check.Message);
                    return new Result<AdhocComponentDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = check.Message,
                        StatusCode = "403",
                        Errors = new List<Errors> { new() { ErrorMessage = check.Message } }
                    };
                }

                // Apply changes only if client provided non-defaults
                if (dto.AdminId != Guid.Empty) e.AdminId = dto.AdminId;
                // dto.SchoolId must equal current school (checked above), so no need to assign

                if (!string.IsNullOrWhiteSpace(dto.ComponentName))
                {
                    // Uniqueness by (name, school, admin) excluding current record
                    bool exists = await _db.AdhocDeductions.AnyAsync(x =>
                        x.Id != id &&
                        x.AdminId == effectiveAdminId &&
                        x.SchoolId == effectiveSchoolId &&
                        x.ComponentName == dto.ComponentName);

                    if (exists)
                    {
                        const string msg = "Component with same name already exists for this school/admin.";
                        return new Result<AdhocComponentDto?>
                        {
                            Success = false,
                            Data = null,
                            Message = msg,
                            StatusCode = "409",
                            Errors = new List<Errors> { new() { ErrorMessage = msg } }
                        };
                    }

                    e.ComponentName = dto.ComponentName;
                }

                await _db.SaveChangesAsync();

                return new Result<AdhocComponentDto?>
                {
                    Success = true,
                    Data = Map(e),
                    Message = "Adhoc deduction updated",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AdhocDeduction.Update failed: id={Id}", id);
                return new Result<AdhocComponentDto?>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to update adhoc deduction",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }



        // Implement interface members

        public async Task<bool> DeleteAsync(int id, int schoolId)
        {
            var result = await DeleteWithResultAsync(id, schoolId);
            return result.Success && result.Data;
        }

        public async Task<Result<bool>> DeleteWithResultAsync(int id, int schoolId)
        {
            _logger.LogInformation("AdhocDeduction.Delete: id={Id}, school={SchoolId}", id, schoolId);

            if (schoolId <= 0)
            {
                return new()
                {
                    Success = false,
                    Data = false,
                    Message = "schoolId is required.",
                    StatusCode = "422"
                };
            }

            try
            {
                // Scope by school to prevent cross-school deletes
                var e = await _db.AdhocDeductions.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == schoolId);
                if (e is null)
                {
                    return new()
                    {
                        Success = false,
                        Data = false,
                        Message = "Adhoc deduction component not found for this school",
                        StatusCode = "404"
                    };
                }

                // (Optional) check if this component is referenced by any Adhoc rows
                bool inUse = await _db.Adhocs.AnyAsync(a => a.AdhocDeductionId == id && a.SchoolId == schoolId);
                if (inUse)
                {
                    const string msg = "Cannot delete: component is in use.";
                    return new()
                    {
                        Success = false,
                        Data = false,
                        Message = msg,
                        StatusCode = "409",
                        Errors = new List<Errors> { new() { ErrorMessage = msg } }
                    };
                }

                _db.AdhocDeductions.Remove(e);
                await _db.SaveChangesAsync();

                return new()
                {
                    Success = true,
                    Data = true,
                    Message = "Adhoc deduction component deleted",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AdhocDeduction.Delete failed: id={Id}", id);
                return new()
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to delete adhoc deduction",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


    }
}
