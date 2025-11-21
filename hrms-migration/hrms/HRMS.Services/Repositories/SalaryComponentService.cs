using HRMS.Entity.DTO.SalaryComponentDTO;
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
using static iText.IO.Util.IntHashtable;

namespace HRMS.Services.Repositories
{
    public class SalaryComponentService : ISalaryComponentService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<SalaryComponentService> _logger;
        private readonly IGenericUserClientRepository _userClient;
        public SalaryComponentService(ApplicationDbContext db,
        ILogger<SalaryComponentService> logger,
        IGenericUserClientRepository userClient)
        {
            _db = db;
            _logger = logger;
            _userClient = userClient;
        }

        private static List<Errors> ToErrors(params string[] messages) =>
            messages.Select(m => new Errors { ErrorMessage = m }).ToList();

        private static SalaryComponentDto Map(SalaryComponent e) => new()
        {
            Id = e.Id,
            AdminId = e.AdminId,
            SchoolId = e.SchoolId,
            ComponentName = e.ComponentName,
            Description = e.Description,
            ParentComponentNameId = e.ParentComponentNameId,
            ParentComponentName = e.ParentComponentName?.ComponentName,
            Percent = e.Percent,
            IsAdd = e.IsAdd,
            IsDeduct = e.IsDeduct,
            IsNet = e.IsNet
        };



        private async Task<(bool Ok, string Message)> AssertHrmsAdminAsync(Guid? adminId, int? schoolId)
        {
            if (adminId is null || adminId == Guid.Empty)
                return (false, "AdminId is required.");

            var res = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{adminId}");
            if (res is null || !res.Success || res.Data is null)
                return (false, "Admin user not found in SMS.");

            // Allowed roles (case-insensitive)
            var allowedRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "super_admin",
                    "it_head",
                    "hrms_admin"
                };

            var roles = res.Data.Roles ?? new List<string>();
            var isAllowed = roles.Any(allowedRoles.Contains);

            if (!isAllowed)
                return (false, "Only super_admin, it_head, or hrms_admin users are allowed to perform this action.");

            if (schoolId.HasValue && res.Data.SchoolId != schoolId.Value)
                return (false, "Admin does not belong to the specified SchoolId.");

            return (true, "");
        }


        public async Task<Result<IEnumerable<SalaryComponentDto>>> GetAllAsync(int schoolId)
        {
            _logger.LogInformation("SalaryComponent.GetAll: school={SchoolId}", schoolId);

            if (schoolId <= 0)
                return new()
                {
                    Success = false,
                    Data = Enumerable.Empty<SalaryComponentDto>(),
                    Message = "schoolId is required.",
                    StatusCode = "422",
                    Errors = ToErrors("schoolId must be > 0")
                };

            try
            {
                var list = await _db.SalaryComponents
                    .AsNoTracking()
                    .Include(x => x.ParentComponentName)
                    .Where(x => x.SchoolId == schoolId)
                    .OrderBy(x => x.ComponentName)
                    .ToListAsync();

                return new()
                {
                    Success = true,
                    Data = list.Select(Map),
                    Message = "Salary components fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryComponent.GetAll failed: school={SchoolId}", schoolId);
                return new()
                {
                    Success = false,
                    Data = Enumerable.Empty<SalaryComponentDto>(),
                    Message = "Failed to fetch salary components.",
                    StatusCode = "500",
                    Errors = ToErrors(ex.Message)
                };
            }
        }

        // GET BY ADMIN (across schools owned by this admin, if that’s your model)
        public async Task<Result<IEnumerable<SalaryComponentDto>>> GetByAdminAsync(Guid adminId)
        {
            _logger.LogInformation("SalaryComponent.GetByAdmin: admin={AdminId}", adminId);

            if (adminId == Guid.Empty)
                return new()
                {
                    Success = false,
                    Data = Enumerable.Empty<SalaryComponentDto>(),
                    Message = "adminId is required.",
                    StatusCode = "422",
                    Errors = ToErrors("adminId must be a non-empty GUID")
                };

            try
            {
                var list = await _db.SalaryComponents
                    .AsNoTracking()
                    .Include(x => x.ParentComponentName)
                    .Where(x => x.AdminId == adminId)
                    .OrderBy(x => x.ComponentName)
                    .ToListAsync();

                return new()
                {
                    Success = true,
                    Data = list.Select(Map),
                    Message = "Salary components fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryComponent.GetByAdmin failed: admin={AdminId}", adminId);
                return new()
                {
                    Success = false,
                    Data = Enumerable.Empty<SalaryComponentDto>(),
                    Message = "Failed to fetch salary components.",
                    StatusCode = "500",
                    Errors = ToErrors(ex.Message)
                };
            }
        }
        public async Task<Result<SalaryComponentDto>> CreateAsync(SalaryComponentCreateDto dto)
        {
            _logger.LogInformation("SalaryComponent.Create requested: admin={AdminId}, school={SchoolId}, name={Name}",
                dto.AdminId, dto.SchoolId, dto.ComponentName);
            try
            {
                if (dto.SchoolId <= 0)
                    return new()
                    {
                        Success = false,
                        Message = "schoolId is required.",
                        StatusCode = "422",
                        Errors = ToErrors("schoolId must be > 0")
                    };

                if (dto.AdminId == Guid.Empty)
                    return new()
                    {
                        Success = false,
                        Message = "adminId is required.",
                        StatusCode = "422",
                        Errors = ToErrors("adminId must be a non-empty GUID")
                    };

                dto.ComponentName = dto.ComponentName?.Trim();

                var name = dto.ComponentName ?? string.Empty;
                var isValidName = System.Text.RegularExpressions.Regex.IsMatch(
                    name,
                    @"[A-Za-z]+(?:[ -][A-Za-z]+)*$");

                if (!isValidName)
                {
                    return new()
                    {
                        Success = false,
                        Message = "ComponentName may contain Alphabets and single spaces or hyphens between words.",
                        StatusCode = "422",
                        Errors = ToErrors("Invalid ComponentName format")
                    };
                }

                var dup = await _db.SalaryComponents.AsNoTracking()
                    .AnyAsync(x => x.SchoolId == dto.SchoolId &&
                                   x.ComponentName != null &&
                                   x.ComponentName.ToLower() == name.ToLower());
                if (dup)
                {
                    return new()
                    {
                        Success = false,
                        Message = "A component with the same name already exists for this school.",
                        StatusCode = "409",
                        Errors = ToErrors("Duplicate component name (case-insensitive)")
                    };
                }

                // Exactly one of IsAdd / IsDeduct must be true
                if (dto.IsAdd && dto.IsDeduct)
                    return new()
                    {
                        Success = false,
                        Message = "isAdd and isDeduct cannot both be true.",
                        StatusCode = "422",
                        Errors = ToErrors("Invalid flags: both true not allowed")
                    };

                // Client cannot create “Net Salary” directly
                if (string.Equals(dto.ComponentName, "Net Salary", StringComparison.OrdinalIgnoreCase))
                    return new()
                    {
                        Success = false,
                        Message = "‘Net Salary’ is system-generated and cannot be created directly.",
                        StatusCode = "422",
                        Errors = ToErrors("Net Salary is reserved")
                    };

                // Parent validity (if provided)
                if (dto.ParentComponentNameId.HasValue)
                {
                    var parentExists = await _db.SalaryComponents.AsNoTracking()
                        .AnyAsync(x => x.Id == dto.ParentComponentNameId.Value && x.SchoolId == dto.SchoolId);
                    if (!parentExists)
                        return new()
                        {
                            Success = false,
                            Message = $"Invalid ParentComponentNameId: {dto.ParentComponentNameId}",
                            StatusCode = "422",
                            Errors = ToErrors("Parent component does not exist in this school")
                        };
                    }

                if (dto.Percent.HasValue && dto.Percent.Value < 0)
                    return new()
                    {
                        Success = false,
                        Message = "Percent cannot be negative or exceed 100",
                        StatusCode = "422",
                        Errors = ToErrors("Percent must be >= 0")
                    };

                

                // HRMS admin validation (SMS)
                var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId);
                if (!adminCheck.Ok)
                {
                    _logger.LogWarning("SalaryComponent.Create blocked: {Reason}", adminCheck.Message);
                    return new()
                    {
                        Success = false,
                        Message = adminCheck.Message,
                        StatusCode = "403",
                        Errors = ToErrors(adminCheck.Message)
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryComponent.Create pre-validation failed");
                return new()
                {
                    Success = false,
                    Message = "Failed to validate request.",
                    StatusCode = "500",
                    Errors = ToErrors(ex.Message)
                };
            }
            try
            {
                var entity = new SalaryComponent
                {
                    AdminId = dto.AdminId,
                    SchoolId = dto.SchoolId,
                    ComponentName = dto.ComponentName,
                    Description = dto.Description,
                    ParentComponentNameId = dto.ParentComponentNameId,
                    Percent = dto.Percent,
                    IsAdd = dto.IsAdd,
                    IsDeduct = dto.IsDeduct,
                    IsNet = false
                };

                _db.SalaryComponents.Add(entity);
                await _db.SaveChangesAsync();

                // Ensure there is one Net component per School (system-managed)
                var hasNet = await _db.SalaryComponents.AsNoTracking()
                    .AnyAsync(x => x.SchoolId == dto.SchoolId && x.IsNet);

                if (!hasNet)
                {
                    var net = new SalaryComponent
                    {
                        AdminId = dto.AdminId,
                        SchoolId = dto.SchoolId,
                        ComponentName = "Net Salary",
                        Description = "System-generated. Net = SUM(additions) - SUM(deductions).",
                        ParentComponentNameId = null,
                        Percent = null,
                        IsAdd = false,
                        IsDeduct = false,
                        IsNet = true
                    };
                    _db.SalaryComponents.Add(net);
                    await _db.SaveChangesAsync();
                }

                // re-load with navs
                entity = await _db.SalaryComponents
                    .Include(x => x.ParentComponentName)
                    .FirstAsync(x => x.Id == entity.Id);

                _logger.LogInformation("SalaryComponent.Create success: id={Id}, name={Name}", entity.Id, entity.ComponentName);

                return new()
                {
                    Success = true,
                    Data = Map(entity),
                    Message = "Salary component created",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryComponent.Create failed: admin={AdminId}, school={SchoolId}, name={Name}",
                    dto.AdminId, dto.SchoolId, dto.ComponentName);

                return new()
                {
                    Success = false,
                    Message = "Failed to create salary component.",
                    StatusCode = "500",
                    Errors = ToErrors(ex.Message)
                };
            }
        }
        public async Task<Result<SalaryComponentDto?>> UpdateAsync(int id, SalaryComponentUpdateDto dto)
        {
            _logger.LogInformation("SalaryComponent.Update requested: id={Id}, admin={AdminId}, school={SchoolId}, name={Name}",
                id, dto.AdminId, dto.SchoolId, dto.ComponentName);

            try
            {
                var e = await _db.SalaryComponents
                    .Include(x => x.ParentComponentName)
                    .FirstOrDefaultAsync(x => x.Id == id);

                if (e is null)
                    return new() { Success = false, Data = null, Message = "Salary component not found", StatusCode = "404" };

                // Net component is system-managed
                if (e.IsNet)
                    return new() { Success = false, Data = null, Message = "‘Net Salary’ component is system-managed and cannot be edited.", StatusCode = "422" };

                // Require schoolId and enforce same-school update
                if (dto.SchoolId <= 0)
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = "schoolId is required.",
                        StatusCode = "422",
                        Errors = ToErrors("schoolId must be > 0")
                    };
                if (dto.SchoolId != e.SchoolId)
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = "Mismatched SchoolId.",
                        StatusCode = "403",
                        Errors = ToErrors("Component belongs to a different school")
                    };

                // Admin must be allowed in this school (SMS)
                if (dto.AdminId == Guid.Empty)
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = "adminId is required.",
                        StatusCode = "422",
                        Errors = ToErrors("adminId must be a non-empty GUID")
                    };


                dto.ComponentName = dto.ComponentName?.Trim();

                if (!string.IsNullOrWhiteSpace(dto.ComponentName))
                {
                    var name = dto.ComponentName.Trim();
                    var isValidName = System.Text.RegularExpressions.Regex.IsMatch(
                        name,
                        @"[A-Za-z]+(?:[ -][A-Za-z]+)*$");
                    if (!isValidName)
                        return new() { Success = false, Data = null, Message = "ComponentName may contain Alphabets and single spaces or hyphens between words.", StatusCode = "422", Errors = ToErrors("Invalid ComponentName format") };

                    var dup = await _db.SalaryComponents.AsNoTracking()
                        .AnyAsync(x => x.Id != id &&
                                       x.SchoolId == e.SchoolId &&
                                       x.ComponentName != null &&
                                       x.ComponentName.ToLower() == name.ToLower());
                    if (dup)
                        return new() { Success = false, Data = null, Message = "A component with the same name already exists for this school.", StatusCode = "409", Errors = ToErrors("Duplicate component name (case-insensitive)") };

                    e.ComponentName = name;
                }

                if (dto.Percent.HasValue && dto.Percent.Value < 0)
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = "Percent cannot be negative or exceed 100",
                        StatusCode = "422",
                        Errors = ToErrors("Percent must be >= 0")
                    };

                var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId);
                if (!adminCheck.Ok)
                {
                    _logger.LogWarning("SalaryComponent.Update blocked: {Reason}", adminCheck.Message);
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = adminCheck.Message,
                        StatusCode = "403",
                        Errors = ToErrors(adminCheck.Message)
                    };
                }

                // Self-parent check
                if (dto.ParentComponentNameId.HasValue && dto.ParentComponentNameId.Value == id)
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = "A component cannot be its own parent.",
                        StatusCode = "422",
                        Errors = ToErrors("Self parent not allowed")
                    };

                var newName = dto.ComponentName ?? e.ComponentName;
                if (dto.ParentComponentNameId.HasValue)
                {
                    var parentExists = await _db.SalaryComponents.AsNoTracking()
                        .AnyAsync(x => x.Id == dto.ParentComponentNameId.Value && x.SchoolId == dto.SchoolId);

                    if (!parentExists)
                        return new()
                        {
                            Success = false,
                            Data = null,
                            Message = $"Invalid ParentComponentNameId: {dto.ParentComponentNameId}",
                            StatusCode = "422",
                            Errors = ToErrors("Parent component does not exist in this school")
                        };
                    }
                    

                // Flags XOR (if supplied)
                if (dto.IsAdd.HasValue || dto.IsDeduct.HasValue)
                {
                    var isAdd = dto.IsAdd ?? e.IsAdd;
                    var isDeduct = dto.IsDeduct ?? e.IsDeduct;

                    // ❗ allow both false; only disallow both true
                    if (isAdd && isDeduct)
                        return new()
                        {
                            Success = false,
                            Data = null,
                            Message = "isAdd and isDeduct cannot both be true.",
                            StatusCode = "422",
                            Errors = ToErrors("Invalid flags: both true not allowed")
                        };

                    e.IsAdd = isAdd;
                    e.IsDeduct = isDeduct;
                }


                // Apply changes
                e.AdminId = dto.AdminId; // we validated adminId above
                e.ComponentName = newName;
                e.Description = dto.Description ?? e.Description;
                e.ParentComponentNameId = dto.ParentComponentNameId;
                e.Percent = dto.Percent;

                await _db.SaveChangesAsync();

                // reload with navs
                var refreshed = await _db.SalaryComponents
                    .Include(x => x.ParentComponentName)
                    .FirstAsync(x => x.Id == id);

                _logger.LogInformation("SalaryComponent.Update success: id={Id}, name={Name}", id, refreshed.ComponentName);

                return new()
                {
                    Success = true,
                    Data = Map(refreshed),
                    Message = "Salary component updated",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryComponent.Update failed: id={Id}", id);
                return new()
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to update salary component.",
                    StatusCode = "500",
                    Errors = ToErrors(ex.Message)
                };
            }
        }

        public async Task<Result<bool>> DeleteAsync(int id, int schoolId)
        {
            _logger.LogInformation("SalaryComponent.Delete: id={Id}, school={SchoolId}", id, schoolId);

            if (schoolId <= 0)
                return new()
                {
                    Success = false,
                    Data = false,
                    Message = "schoolId is required.",
                    StatusCode = "422",
                    Errors = ToErrors("schoolId must be > 0")
                };

            try
            {
                var e = await _db.SalaryComponents.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == schoolId);
                if (e is null)
                    return new() { Success = false, Data = false, Message = "Salary component not found", StatusCode = "404" };

                if (e.IsNet)
                    return new()
                    {
                        Success = false,
                        Data = false,
                        Message = "‘Net Salary’ component cannot be deleted.",
                        StatusCode = "422",
                        Errors = ToErrors("Net component is system-managed")
                    };

                // (optional) check usage before delete…

                _db.SalaryComponents.Remove(e);
                await _db.SaveChangesAsync();

                _logger.LogInformation("SalaryComponent.Delete success: id={Id}, school={SchoolId}", id, schoolId);

                return new() { Success = true, Data = true, Message = "Salary component deleted", StatusCode = "200" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryComponent.Delete failed: id={Id}, school={SchoolId}", id, schoolId);
                return new()
                {
                    Success = false,
                    Data = false,
                    Message = "This salary component is in use in existing payroll records.Remove it from those records before deleting the component.",
                    StatusCode = "500",
                    Errors = ToErrors(ex.Message)
                };
            }
        
        }

    }
}
