// SalaryOnHoldService.cs  (replace file)
using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.SalaryOnHoldDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HRMS.Services.Repositories
{
    public class SalaryOnHoldService : ISalaryOnHoldService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<SalaryOnHoldService> _logger;
        private readonly IGenericUserClientRepository _userClient;

        public SalaryOnHoldService(
            ApplicationDbContext context,
            ILogger<SalaryOnHoldService> logger,
            IGenericUserClientRepository userClient)
        {
            _context = context;
            _logger = logger;
            _userClient = userClient;
        }

        // --- helpers ---------------------------------------------------------

        private static SalaryOnHoldDto Map(SalaryOnHold e) => new()
        {
            Id = e.Id,
            UserId = e.UserId,
            AdminId = e.AdminId,
            SchoolId = e.SchoolId,
            PayAction = e.PayAction.ToString(),
            StartPeriod = e.StartPeriod
        };

        private async Task<(bool Ok, string Message)> EnsureUserExistsAsync(Guid userId)
        {
            try
            {
                var res = await _userClient.GetAsync<Result<UserResponse>>(
                    $"{ApiConstants.GetUserDetails}/{userId}");

                if (res is { Success: true } && res.Data != null) return (true, "");
                return (false, "User not found in SMS.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "User existence check failed for {UserId}", userId);
                return (false, "Failed to validate user from SMS.");
            }
        }

        private async Task<(bool Ok, string Message, UserResponse? Admin)> EnsureAdminAsync(Guid adminId, int schoolId)
        {
            try
            {
                var res = await _userClient.GetAsync<Result<UserResponse>>(
                    $"{ApiConstants.GetUserDetails}/{adminId}");

                if (res is not { Success: true } || res.Data is null)
                    return (false, "Admin user not found in SMS.", null);

                var roles = res.Data.Roles ?? Enumerable.Empty<string>();

                // ✅ Allow any of these roles
                var allowedRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "super_admin",
                        "it_head",
                        "hrms_admin"
                    };

                var matchedRole = roles.FirstOrDefault(r => allowedRoles.Contains(r));
                var isAdmin = matchedRole != null;

                if (!isAdmin)
                    return (false, "User does not have required admin role.", null);

                if (res.Data.SchoolId != schoolId)
                    _logger.LogWarning("Admin {AdminId} belongs to school {AdminSchool} but request is for {SchoolId}",
                        adminId, res.Data.SchoolId, schoolId);

                // (Optional) log which role granted access
                _logger.LogInformation("Admin {AdminId} authorized with role {Role}", adminId, matchedRole);

                return (true, "", res.Data);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Admin validation failed for {AdminId}", adminId);
                return (false, "Failed to validate admin from SMS.", null);
            }
        }


        private async Task<Dictionary<Guid, UserResponse>> LoadUsersBySchoolAsync(int schoolId)
        {
            try
            {
                var res = await _userClient.GetAsync<Result<List<UserResponse>>>(
                    $"{ApiConstants.GetAllUsers}/{schoolId}");

                if (res is { Success: true } && res.Data != null)
                {
                    var dict = new Dictionary<Guid, UserResponse>();
                    foreach (var u in res.Data)
                    {
                        if (u.Id.HasValue && u.Id.Value != Guid.Empty)
                        {
                            dict[u.Id.Value] = u;
                        }
                    }
                    return dict;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Fetch users by school failed for {SchoolId}", schoolId);
            }
            return new Dictionary<Guid, UserResponse>();
        }

        // --- create ----------------------------------------------------------

        public async Task<Result<SalaryOnHoldDto>> CreateAsync(CreateSalaryOnHoldDto dto)
        {
            _logger.LogInformation("SOH.Create: admin={AdminId}, school={SchoolId}, user={UserId}, action={Action}",
                dto.AdminId, dto.SchoolId, dto.UserId, dto.PayAction);

            // validate admin
            var a = await EnsureAdminAsync(dto.AdminId, dto.SchoolId);
            if (!a.Ok)
            {
                return new Result<SalaryOnHoldDto>
                {
                    Success = false,
                    Message = a.Message,
                    StatusCode = "403",
                    Errors = new List<Errors> { new() { ErrorMessage = a.Message } }
                };
            }

            // validate user
            var u = await EnsureUserExistsAsync(dto.UserId);
            if (!u.Ok)
            {
                return new Result<SalaryOnHoldDto>
                {
                    Success = false,
                    Message = u.Message,
                    StatusCode = "404",
                    Errors = new List<Errors> { new() { ErrorMessage = u.Message } }
                };
            }

            try
            {
                var existing = await _context.SalaryOnHolds
                    .FirstOrDefaultAsync(s => s.UserId == dto.UserId);

                if (existing == null)
                {
                    var entity = new SalaryOnHold
                    {
                        UserId = dto.UserId,
                        AdminId = dto.AdminId,
                        SchoolId = dto.SchoolId,
                        PayAction = dto.PayAction,
                        StartPeriod = dto.StartPeriod
                    };
                    _context.SalaryOnHolds.Add(entity);
                    await _context.SaveChangesAsync();
                    return new Result<SalaryOnHoldDto>
                    {
                        Success = true,
                        Data = Map(entity),
                        Message = "SalaryOnHold created",
                        StatusCode = "201"
                    };
                }
                else
                {
                    // upsert logic consistent with your previous endpoint
                    existing.AdminId = dto.AdminId;
                    existing.SchoolId = dto.SchoolId;
                    existing.PayAction = dto.PayAction;
                    existing.StartPeriod = dto.StartPeriod;

                    _context.SalaryOnHolds.Update(existing);
                    await _context.SaveChangesAsync();

                    return new Result<SalaryOnHoldDto>
                    {
                        Success = true,
                        Data = Map(existing),
                        Message = "SalaryOnHold updated",
                        StatusCode = "200"
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SOH.Create failed");
                return new Result<SalaryOnHoldDto>
                {
                    Success = false,
                    Message = "Error saving SalaryOnHold",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // --- edit by object id -----------------------------------------------

        public async Task<Result<SalaryOnHoldDto>> EditAsync(int id, SalaryOnHoldDto dto)
        {
            _logger.LogInformation("SOH.Edit: id={Id}, admin={AdminId}", id, dto.AdminId);

            // validate admin
            var a = await EnsureAdminAsync(dto.AdminId, dto.SchoolId);
            if (!a.Ok)
            {
                return new Result<SalaryOnHoldDto>
                {
                    Success = false,
                    Message = a.Message,
                    StatusCode = "403",
                    Errors = new List<Errors> { new() { ErrorMessage = a.Message } }
                };
            }

            // validate affected user
            var u = await EnsureUserExistsAsync(dto.UserId);
            if (!u.Ok)
            {
                return new Result<SalaryOnHoldDto>
                {
                    Success = false,
                    Message = u.Message,
                    StatusCode = "404",
                    Errors = new List<Errors> { new() { ErrorMessage = u.Message } }
                };
            }

            var e = await _context.SalaryOnHolds.FirstOrDefaultAsync(x => x.Id == id);
            if (e == null)
            {
                return new Result<SalaryOnHoldDto>
                {
                    Success = false,
                    Message = "SalaryOnHold object not found",
                    StatusCode = "404"
                };
            }

            e.AdminId = dto.AdminId;
            e.SchoolId = dto.SchoolId;
            e.UserId = dto.UserId;
            e.PayAction = Enum.TryParse<PayAction>(dto.PayAction, true, out var act) ? act : e.PayAction;
            e.StartPeriod = dto.StartPeriod;

            await _context.SaveChangesAsync();

            return new Result<SalaryOnHoldDto>
            {
                Success = true,
                Data = Map(e),
                Message = "SalaryOnHold updated successfully",
                StatusCode = "200"
            };
        }

        // --- get all by school -----------------------------------------------

        public async Task<Result<IEnumerable<SalaryOnHoldDto>>> GetAllBySchoolAsync(int schoolId)
        {
            _logger.LogInformation("SOH.List: school={SchoolId}", schoolId);

            try
            {
                var users = await LoadUsersBySchoolAsync(schoolId);

                var activeUsers = users.Where(u => u.Value.Status == UserStatus.Active)
                             .ToDictionary(u => u.Key, u => u.Value);

                var rows = await _context.SalaryOnHolds
                    .AsNoTracking()
                    .Where(x => x.SchoolId == schoolId)
                    .OrderByDescending(x => x.StartPeriod)
                    .ToListAsync();

                var data = rows.Where(e => activeUsers.ContainsKey(e.UserId)) 
                      .Select(e =>
                      {
                          activeUsers.TryGetValue(e.UserId, out var u);

                          return new SalaryOnHoldDto
                          {
                                Id = e.Id,
                                EmpId = u?.employeeId ?? "",
                                UserId = e.UserId,
                                AdminId = e.AdminId,
                                SchoolId = e.SchoolId,
                                PayAction = e.PayAction.ToString(),
                                StartPeriod = e.StartPeriod,
                                FirstName = u?.FirstName,
                                MiddleName = u?.MiddleName ?? "",
                                LastName = u?.LastName
                            };
                        }).ToList();

                return new Result<IEnumerable<SalaryOnHoldDto>>
                {
                    Success = true,
                    Data = data,
                    Message = "Fetched salary on hold records for active users",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SOH.List failed for school={SchoolId}", schoolId);
                return new Result<IEnumerable<SalaryOnHoldDto>>
                {
                    Success = false,
                    Data = null,
                    Message = "Error fetching SalaryOnHold records",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<SalaryOnHoldDto?>> GetByIdAsync(int id)
        {
            try
            {
                var e = await _context.SalaryOnHolds.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
                if (e == null)
                {
                    return new Result<SalaryOnHoldDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = "SalaryOnHold object not found",
                        StatusCode = "404"
                    };
                }

                var dto = Map(e);

                // enrich names
                var user = await _userClient.GetAsync<Result<UserResponse>>(
                    $"{ApiConstants.GetUserDetails}/{e.UserId}");
                if (user is { Success: true } && user.Data != null)
                {
                    dto.EmpId = user.Data.employeeId;
                    dto.FirstName = user.Data.FirstName;
                    dto.MiddleName = user.Data.MiddleName ?? "";
                    dto.LastName = user.Data.LastName;
                }

                return new Result<SalaryOnHoldDto?>
                {
                    Success = true,
                    Data = dto,
                    Message = "Fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SOH.GetById failed: id={Id}", id);
                return new Result<SalaryOnHoldDto?>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to fetch",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // --- keep (if you still need lookup by user) -------------------------

        public async Task<Result<SalaryOnHoldDto?>> GetByUserAsync(Guid userId)
        {
            _logger.LogInformation("SOH.GetByUser: {UserId}", userId);

            try
            {
                var e = await _context.SalaryOnHolds.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId);
                if (e == null)
                {
                    return new Result<SalaryOnHoldDto?>
                    {
                        Success = false,
                        Message = "User not found",
                        StatusCode = "404",
                        Data = null
                    };
                }

                return new Result<SalaryOnHoldDto?>
                {
                    Success = true,
                    Data = Map(e),
                    Message = "Fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SOH.GetByUser failed: {UserId}", userId);
                return new Result<SalaryOnHoldDto?>
                {
                    Success = false,
                    Message = "Failed to fetch record",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        // SalaryOnHoldService.cs  (add this method inside the class)
        public async Task<Result<bool>> DeleteAsync(int id)
        {
            _logger.LogInformation("SOH.Delete: id={Id}", id);

            try
            {
                var entity = await _context.SalaryOnHolds.FirstOrDefaultAsync(x => x.Id == id);
                if (entity is null)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "SalaryOnHold object not found",
                        StatusCode = "404"
                    };
                }

                _context.SalaryOnHolds.Remove(entity);
                await _context.SaveChangesAsync();

                _logger.LogInformation("SOH.Delete success: id={Id}", id);
                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "SalaryOnHold deleted successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SOH.Delete failed: id={Id}", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to delete SalaryOnHold",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

    }
}
