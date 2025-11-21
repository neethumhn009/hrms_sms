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
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Repositories
{
    public class AdhocEarningService : IAdhocEarningService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<AdhocEarningService> _logger;
        private readonly IGenericUserClientRepository _userClient;
        
        public AdhocEarningService(
            ApplicationDbContext db,
            ILogger<AdhocEarningService> logger,
            IGenericUserClientRepository userClient)
        {
                _db = db;
                _logger = logger;
                _userClient = userClient;
        }


        private static AdhocComponentDto Map(AdhocEarning e) => new()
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
                string.Equals(r, "hrms_admin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(r, "super_admin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(r, "it_head" , StringComparison.OrdinalIgnoreCase));

            if (!isAdmin)
                return (false, "Only hrms_admin users are allowed to perform this action.");

            if (schoolId.HasValue && res.Data.SchoolId != schoolId.Value)
                return (false, "Admin does not belong to the specified SchoolId.");

            return (true, "");
        }

        public async Task<Result<IEnumerable<AdhocComponentDto>>> GetBySchoolAsync(int schoolId)
        {
            _logger.LogInformation("AdhocEarning.GetBySchool: {SchoolId}", schoolId);
            try
            {
                var list = await _db.AdhocEarnings
                    .AsNoTracking()
                    .Where(x => x.SchoolId == schoolId)
                    .OrderBy(x => x.ComponentName)
                    .ToListAsync();

                return new Result<IEnumerable<AdhocComponentDto>>
                {
                    Success = true,
                    Data = list.Select(Map).ToList(),
                    Message = "Earnings fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AdhocEarning.GetBySchool failed for {SchoolId}", schoolId);
                return new Result<IEnumerable<AdhocComponentDto>>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to fetch earnings by school.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }
        public async Task<AdhocComponentDto?> GetByIdAsync(int id)
        {
            var e = await _db.AdhocEarnings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            return e is null ? null : Map(e);
        }
        public async Task<Result<AdhocComponentDto>> CreateAsync(AdhocComponentCreateDto dto)
        {
            _logger.LogInformation("AdhocEarning.Create: admin={AdminId}, school={SchoolId}, name={Name}",
                dto.AdminId, dto.SchoolId, dto.ComponentName);

            try
            {
                // admin validation (hrms_admin + school)
                var check = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId);
                if (!check.Ok)
                {
                    _logger.LogWarning("AdhocEarning.Create blocked: {Reason}", check.Message);
                    return new Result<AdhocComponentDto>
                    {
                        Success = false,
                        Message = check.Message,
                        StatusCode = "403",
                        Errors = new List<Errors> { new() { ErrorMessage = check.Message } }
                    };
                }

                // duplicate name within same school/admin
                var exists = await _db.AdhocEarnings.AnyAsync(x =>
                    x.AdminId == dto.AdminId && x.SchoolId == dto.SchoolId && x.ComponentName == dto.ComponentName);

                if (exists)
                {
                    const string msg = "Component with same name already exists for this school/admin.";
                    _logger.LogWarning("AdhocEarning.Create duplicate: {Name} school={SchoolId}", dto.ComponentName, dto.SchoolId);
                    return new Result<AdhocComponentDto>
                    {
                        Success = false,
                        Message = msg,
                        StatusCode = "409",
                        Errors = new List<Errors> { new() { ErrorMessage = msg } }
                    };
                }

                var entity = new AdhocEarning
                {
                    AdminId = dto.AdminId,
                    SchoolId = dto.SchoolId,
                    ComponentName = dto.ComponentName
                };

                _db.AdhocEarnings.Add(entity);
                await _db.SaveChangesAsync();

                var data = Map(entity);
                _logger.LogInformation("AdhocEarning.Create success: id={Id}", data.Id);

                return new Result<AdhocComponentDto>
                {
                    Success = true,
                    Data = data,
                    Message = "Adhoc earning created",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AdhocEarning.Create failed");
                return new Result<AdhocComponentDto>
                {
                    Success = false,
                    Message = "Failed to create adhoc earning",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<AdhocComponentDto?>> UpdateAsync(int id, AdhocComponentUpdateDto dto)
        {
            _logger.LogInformation("AdhocEarning.Update: id={Id}", id);

            try
            {
                var e = await _db.AdhocEarnings.FirstOrDefaultAsync(x => x.Id == id);
                if (e is null)
                {
                    return new Result<AdhocComponentDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Earning component not found",
                        StatusCode = "404"
                    };
                }

                // Resolve "effective" values; since dto.AdminId/dto.SchoolId are non-nullable,
                // interpret Guid.Empty/0 as "not supplied".
                var effectiveAdminId = dto.AdminId != Guid.Empty ? dto.AdminId : e.AdminId;
                var effectiveSchoolId = dto.SchoolId > 0 ? dto.SchoolId : e.SchoolId;

                // Require schoolId in the request and enforce same-school updates only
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

                // Permission check (admin must be valid for this school)
                var check = await AssertHrmsAdminAsync(effectiveAdminId, effectiveSchoolId);
                if (!check.Ok)
                {
                    _logger.LogWarning("AdhocEarning.Update blocked: {Reason}", check.Message);
                    return new Result<AdhocComponentDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = check.Message,
                        StatusCode = "403",
                        Errors = new List<Errors> { new() { ErrorMessage = check.Message } }
                    };
                }

                // Apply explicit changes if caller provided non-defaults
                if (dto.AdminId != Guid.Empty) e.AdminId = dto.AdminId;
                // dto.SchoolId must match current school (checked above), so no need to set it

                if (!string.IsNullOrWhiteSpace(dto.ComponentName))
                {
                    // Uniqueness by (name, school, admin) excluding current record
                    bool exists = await _db.AdhocEarnings.AnyAsync(x =>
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
                    Message = "Adhoc earning updated",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AdhocEarning.Update failed: id={Id}", id);
                return new Result<AdhocComponentDto?>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to update adhoc earning",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // Implement the interface members with required schoolId and school scoping

        public async Task<bool> DeleteAsync(int id, int schoolId)
        {
            var result = await DeleteWithResultAsync(id, schoolId);
            return result.Success && result.Data;
        }

        public async Task<Result<bool>> DeleteWithResultAsync(int id, int schoolId)
        {
            _logger.LogInformation("AdhocEarning.Delete: id={Id}, school={SchoolId}", id, schoolId);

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
                var e = await _db.AdhocEarnings.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == schoolId);
                if (e is null)
                {
                    return new()
                    {
                        Success = false,
                        Data = false,
                        Message = "Adhoc earning component not found for this school",
                        StatusCode = "404"
                    };
                }

                // Optional: prevent delete if referenced in Adhoc rows
                bool inUse = await _db.Adhocs.AnyAsync(a => a.AdhocEarningId == id && a.SchoolId == schoolId);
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

                _db.AdhocEarnings.Remove(e);
                await _db.SaveChangesAsync();

                return new()
                {
                    Success = true,
                    Data = true,
                    Message = "Adhoc earning component deleted",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AdhocEarning.Delete failed: id={Id}", id);
                return new()
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to delete adhoc earning",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

    }
}
