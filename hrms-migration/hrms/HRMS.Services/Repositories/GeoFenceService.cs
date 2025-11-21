using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.GeoFenceDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;


public class GeoFenceService : IGeoFenceService
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<GeoFenceService> _logger;
    private readonly IGenericUserClientRepository _userClient;

    public GeoFenceService(
        ApplicationDbContext db,
        ILogger<GeoFenceService> logger,
        IGenericUserClientRepository userClient)
    {
        _db = db;
        _logger = logger;
        _userClient = userClient;
    }

    private async Task<(bool IsValid, string ErrorMessage)> ValidateUserExistsAsync(Guid userId)
    {
        _logger.LogDebug("Validating user existence for UserId: {UserId}", userId);

        try
        {
            var existsResult = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{userId}");
            if (existsResult?.Success == true && existsResult.Data)
            {
                _logger.LogDebug("User validation successful for UserId: {UserId}", userId);
                return (true, string.Empty);
            }

            _logger.LogWarning("User validation failed - user not found in SMS system. UserId: {UserId}", userId);
            return (false, $"User with ID '{userId}' does not exist in the system. Please verify the user ID and ensure the user is registered.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating user existence for UserId: {UserId}", userId);
            return (false, $"Unable to validate user '{userId}' due to system error. Please try again later or contact support.");
        }
    }

    private async Task<(bool IsValid, string ErrorMessage)> ValidateSchoolExistsAsync(int schoolId)
    {
        _logger.LogDebug("Validating school existence for SchoolId: {SchoolId}", schoolId);

        try
        {
            var existsResult = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckSchoolExists}/{schoolId}");
            if (existsResult?.Success == true && existsResult.Data)
                return (true, string.Empty);

            _logger.LogWarning("School validation failed - not found. SchoolId: {SchoolId}", schoolId);
            return (false, $"School with ID '{schoolId}' does not exist.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating school existence for SchoolId: {SchoolId}", schoolId);
            return (false, $"Unable to validate school '{schoolId}' due to system error.");
        }
    }

    private async Task<(bool IsValid, string ErrorMessage, UserResponse? UserData)> ValidateUserWithDetailsAsync(Guid userId)
    {
        _logger.LogDebug("Validating user with details for UserId: {UserId}", userId);

        try
        {
            var userResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");

            if (userResult?.Success == true && userResult.Data != null && userResult.Data.Id.HasValue)
            {
                var user = userResult.Data;

                if (user.Status != UserStatus.Active)
                {
                    _logger.LogWarning("User validation failed - user is not active. UserId: {UserId}, Status: {Status}", userId, user.Status);
                    return (false, $"User '{userId}' is not active and cannot perform this action.", null);
                }

                _logger.LogDebug("User validation with details successful for UserId: {UserId}, Name: {FirstName} {LastName}",
                    userId, user.FirstName, user.LastName);
                return (true, string.Empty, user);
            }

            _logger.LogWarning("User validation with details failed - user not found or invalid. UserId: {UserId}", userId);
            return (false, $"User with ID '{userId}' does not exist or is invalid in the system.", null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating user details for UserId: {UserId}", userId);
            return (false, $"Unable to validate user '{userId}' due to system error. Please try again later or contact support.", null);
        }
    }

    private async Task<(bool IsValid, string ErrorMessage)> ValidateAdminWithRoleAsync(Guid adminId, string role)
    {
        // Backward-compatible single-role wrapper
        return await ValidateAdminWithRolesAsync(adminId, new[] { role });
    }

    private async Task<(bool IsValid, string ErrorMessage)> ValidateAdminWithRolesAsync(
        Guid adminId,
        IEnumerable<string>? allowedRoles = null)
    {
        if (adminId == Guid.Empty)
            return (false, "AdminId is required.");

        // Default roles if none provided
        var defaultAllowedRoles = new[] { "super_admin", "it_head", "hrms_admin" };
        var rolesToCheck = (allowedRoles is null || !allowedRoles.Any())
            ? defaultAllowedRoles
            : allowedRoles;

        _logger.LogDebug("Validating admin existence and roles for AdminId: {AdminId}, AllowedRoles: {Roles}",
            adminId, string.Join(", ", rolesToCheck));

        var (ok, err, user) = await ValidateUserWithDetailsAsync(adminId);
        if (!ok || user == null) return (false, err);

        var allowed = new HashSet<string>(rolesToCheck, StringComparer.OrdinalIgnoreCase);
        var userRoles = user.Roles ?? new List<string>();

        var hasAllowedRole = userRoles.Any(r => allowed.Contains(r));

        if (!hasAllowedRole)
        {
            _logger.LogWarning("Admin validation failed - user lacks required roles. AdminId: {AdminId}, Required: {Roles}",
                adminId, string.Join(", ", allowed));
            return (false, $"User '{adminId}' is not authorized. Requires one of: {string.Join(", ", allowed)}.");
        }

        _logger.LogDebug("Admin role validation successful. AdminId: {AdminId}, MatchedRole: {Role}",
            adminId, userRoles.FirstOrDefault(r => allowed.Contains(r)) ?? "(none)");

        return (true, string.Empty);
    }



    // ======= HOME FENCE =======

    public async Task<Result<HomeFenceDto>> SetHomeLocationAsync(SetHomeLocationRequest req, CancellationToken ct = default)
    {
        _logger.LogInformation("SetHomeLocation requested for UserId: {UserId}", req.UserId);

        // Validate target user in SMS
        var (userOk, userErr) = await ValidateUserExistsAsync(req.UserId);
        if (!userOk)
            return new Result<HomeFenceDto> { Success = false, Message = userErr, StatusCode = "400" };

        // Fetch or create fence record
        var fence = await _db.EmployeeGeoFences.FirstOrDefaultAsync(x => x.UserId == req.UserId, ct);
        if (fence == null)
        {
            fence = new EmployeeGeoFence { UserId = req.UserId };
            _db.EmployeeGeoFences.Add(fence);
        }
        else if (fence.HomeLat.HasValue && fence.HomeLon.HasValue)
        {
            // Preserve original conflict behavior: home can be set only once (reset via HR)
            return new Result<HomeFenceDto>
            {
                Success = false,
                Message = "Home location already set. Kindly contact HR to reset.",
                StatusCode = "409"
            };
        }

        // Save only lat/lon (no radius handling here)
        fence.HomeLat = Math.Round(req.Latitude, 6);
        fence.HomeLon = Math.Round(req.Longitude, 6);
        fence.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return new Result<HomeFenceDto>
        {
            Success = true,
            Data = new HomeFenceDto
            {
                HomeLat = fence.HomeLat,
                HomeLon = fence.HomeLon,
                HomeRadius = fence.HomeRadius // may be null or previously set by admin; not modified here
            },
            Message = "Home location saved.",
            StatusCode = "200"
        };
    }

    public async Task<Result<bool>> DeleteHomeLocationAsync(Guid userId, Guid adminId, CancellationToken ct = default)
    {
        _logger.LogInformation("DeleteHomeLocation requested by AdminId: {AdminId} for UserId: {UserId}", adminId, userId);

        // Admin must be hrms_admin (validated via SMS GetUserDetails)
        var (adminOk, adminErr) = await ValidateAdminWithRolesAsync(adminId);
        if (!adminOk)
            return new Result<bool> { Success = false, Data = false, Message = adminErr, StatusCode = "403" };

        // Target user must exist in SMS (consistent with your other flows)
        var (userOk, userErr) = await ValidateUserExistsAsync(userId);
        if (!userOk)
            return new Result<bool> { Success = false, Data = false, Message = userErr, StatusCode = "400" };

        var fence = await _db.EmployeeGeoFences.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (fence == null || (!fence.HomeLat.HasValue && !fence.HomeLon.HasValue && !fence.HomeRadius.HasValue))
        {
            return new Result<bool>
            {
                Success = false,
                Data = false,
                Message = "Home location not found for this user.",
                StatusCode = "404"
            };
        }

        // Reset home fields (admin reset)
        fence.HomeLat = null;
        fence.HomeLon = null;
        fence.HomeRadius = null;
        fence.UpdatedAtUtc = DateTime.UtcNow;

        _db.EmployeeGeoFences.Update(fence);
        await _db.SaveChangesAsync(ct);

        return new Result<bool>
        {
            Success = true,
            Data = true,
            Message = "Home location reset successfully.",
            StatusCode = "200"
        };
    }


    public async Task<Result<HomeFenceDto>> SetHomeRadiusAsync(SetHomeRadiusRequest req, CancellationToken ct = default)
    {
        _logger.LogInformation("SetHomeRadius requested by AdminId: {SchoolId}, {AdminId} for UserId: {UserId}, Radius: {Radius}",
           req.SchoolId, req.AdminId, req.UserId, req.RadiusMeters);

        var (schoolOk, schoolErr) = await ValidateSchoolExistsAsync(req.SchoolId);
        if (!schoolOk)
            return new Result<HomeFenceDto> { Success = false, Message = schoolErr, StatusCode = "400" };

        // Admin must be hrms_admin
        var (adminOk, adminErr) = await ValidateAdminWithRolesAsync(req.AdminId);
        if (!adminOk)
            return new Result<HomeFenceDto> { Success = false, Message = adminErr, StatusCode = "403" };

        // Target user must exist in SMS
        var (userOk, userErr) = await ValidateUserExistsAsync(req.UserId);
        if (!userOk)
            return new Result<HomeFenceDto> { Success = false, Message = userErr, StatusCode = "400" };

        // Locate existing geo-fence
        var fence = await _db.EmployeeGeoFences.FirstOrDefaultAsync(x => x.UserId == req.UserId, ct);
        if (fence == null || !fence.HomeLat.HasValue || !fence.HomeLon.HasValue)
        {
            return new Result<HomeFenceDto>
            {
                Success = false,
                Message = "Home location is not set for this user. Please set Home latitude/longitude first.",
                StatusCode = "409"
            };
        }

        // Update radius
        fence.HomeRadius = Math.Round(req.RadiusMeters, 2);
        fence.UpdatedAtUtc = DateTime.UtcNow;

        _db.Update(fence);
        await _db.SaveChangesAsync(ct);

        return new Result<HomeFenceDto>
        {
            Success = true,
            Data = new HomeFenceDto
            {
                HomeLat = fence.HomeLat,
                HomeLon = fence.HomeLon,
                HomeRadius = fence.HomeRadius
            },
            Message = "Home radius updated.",
            StatusCode = "200"
        };
    }
    public async Task<Result<HomeFenceDto>> GetHomeFenceAsync(Guid userId, CancellationToken ct = default)
    {
        var fence = await _db.EmployeeGeoFences.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (fence == null)
            return new Result<HomeFenceDto> { Success = false, Message = "Home geofence not set.", StatusCode = "404" };

        return new Result<HomeFenceDto>
        {
            Success = true,
            Data = new HomeFenceDto { HomeLat = fence.HomeLat, HomeLon = fence.HomeLon, HomeRadius = fence.HomeRadius },
            Message = "OK",
            StatusCode = "200"
        };
    }

    // ======= BRANCH (WFO) =======

    public async Task<Result<BranchFenceDto>> CreateBranchAsync(CreateBranchLocationRequest req, CancellationToken ct = default)
    {
        _logger.LogInformation("CreateBranch requested by AdminId: {AdminId} for SchoolId: {SchoolId}", req.AdminId, req.SchoolId);

        // Admin validation
        var (adminOk, adminErr) = await ValidateAdminWithRolesAsync(req.AdminId);
        if (!adminOk)
            return new Result<BranchFenceDto> { Success = false, Message = adminErr, StatusCode = "403" };

        // Create
        var branch = new CompanyBranchLocation
        {
            Name = req.Name.Trim(),
            Lat = Math.Round(req.Latitude, 6),
            Lon = Math.Round(req.Longitude, 6),
            Radius = Math.Round(req.RadiusMeters, 2),
            Active = true
        };

        var (schoolOk, schoolErr) = await ValidateSchoolExistsAsync(req.SchoolId);
        if (!schoolOk)
            return new Result<BranchFenceDto> { Success = false, Message = schoolErr, StatusCode = "400" }; 

        _db.CompanyBranchLocations.Add(branch);
        await _db.SaveChangesAsync(ct);

        return new Result<BranchFenceDto>
        {
            Success = true,
            Data = new BranchFenceDto
            {
                BranchId = branch.Id,
                Name = branch.Name,
                Lat = branch.Lat,
                Lon = branch.Lon,
                Radius = branch.Radius,
                SchoolId = req.SchoolId
            },
            Message = "Branch created.",
            StatusCode = "201"
        };
    }

    public async Task<Result<BranchFenceDto>> UpdateBranchAsync(int id, UpdateBranchLocationRequest req, CancellationToken ct = default)
    {
        _logger.LogInformation("UpdateBranch requested by AdminId: {AdminId} for SchoolId: {SchoolId}, BranchId: {BranchId}",
            req.AdminId, req.SchoolId, id);

        var (adminOk, adminErr) = await ValidateAdminWithRolesAsync(req.AdminId);
        if (!adminOk)
            return new Result<BranchFenceDto> { Success = false, Message = adminErr, StatusCode = "403" };

        var branch = await _db.CompanyBranchLocations.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (branch == null)
            return new Result<BranchFenceDto> { Success = false, Message = "Branch not found.", StatusCode = "404" };

        if (!string.IsNullOrWhiteSpace(req.Name)) branch.Name = req.Name.Trim();
        if (req.Latitude.HasValue) branch.Lat = Math.Round(req.Latitude.Value, 6);
        if (req.Longitude.HasValue) branch.Lon = Math.Round(req.Longitude.Value, 6);
        if (req.RadiusMeters.HasValue) branch.Radius = Math.Round(req.RadiusMeters.Value, 2);
        branch.UpdatedAtUtc = DateTime.UtcNow;

        // Optional: branch.SchoolId = req.SchoolId; // if your model supports it

        await _db.SaveChangesAsync(ct);

        return new Result<BranchFenceDto>
        {
            Success = true,
            Data = new BranchFenceDto
            {
                BranchId = branch.Id,
                Name = branch.Name,
                Lat = branch.Lat,
                Lon = branch.Lon,
                Radius = branch.Radius,
                SchoolId = req.SchoolId
            },
            Message = "Branch updated.",
            StatusCode = "200"
        };
    }

    public async Task<Result<bool>> DeleteBranchAsync(int id, int schoolId, Guid adminId, CancellationToken ct = default)
    {
        _logger.LogInformation("DeleteBranch requested by AdminId: {AdminId} for SchoolId: {SchoolId}, BranchId: {BranchId}",
            adminId, schoolId, id);

        var (adminOk, adminErr) = await ValidateAdminWithRolesAsync(adminId);
        if (!adminOk)
            return new Result<bool> { Success = false, Data = false, Message = adminErr, StatusCode = "403" };

        var (schoolOk, schoolErr) = await ValidateSchoolExistsAsync(schoolId);
        if (!schoolOk)
            return new Result<bool> { Success = false, Data = false, Message = schoolErr, StatusCode = "400" };

        // Fetch branch (optionally scope by SchoolId if the column exists in your model)
        var branchQuery = _db.CompanyBranchLocations.AsQueryable()
            .Where(b => b.Id == id);
        // .Where(b => b.SchoolId == schoolId); // <-- uncomment if your entity has SchoolId (int)

        var branch = await branchQuery.FirstOrDefaultAsync(ct);
        if (branch == null)
            return new Result<bool> { Success = false, Data = false, Message = "Branch not found.", StatusCode = "404" };

        // Prevent hard delete if assigned to employees
        var inUse = await _db.EmployeeBranchAssignments
            .AnyAsync(a => a.BranchLocationId == id, ct);

        if (inUse)
        {
            return new Result<bool>
            {
                Success = false,
                Data = false,
                Message = "Branch is assigned to one or more employees. Unassign them before deleting.",
                StatusCode = "409"
            };
        }

        _db.CompanyBranchLocations.Remove(branch);
        await _db.SaveChangesAsync(ct);

        return new Result<bool> { Success = true, Data = true, Message = "Branch deleted.", StatusCode = "200" };
    }


    public async Task<Result<bool>> UnassignBranchAsync(UnassignBranchRequest req, CancellationToken ct = default)
    {
        _logger.LogInformation("UnassignBranch requested by AdminId: {AdminId} for SchoolId: {SchoolId}, UserId: {UserId}, BranchId: {BranchId}",
            req.AdminId, req.SchoolId, req.UserId, req.BranchLocationId);

        // Admin must be hrms_admin
        var (adminOk, adminErr) = await ValidateAdminWithRolesAsync(req.AdminId);
        if (!adminOk)
            return new Result<bool> { Success = false, Data = false, Message = adminErr, StatusCode = "403" };

        // School must exist
        var (schoolOk, schoolErr) = await ValidateSchoolExistsAsync(req.SchoolId);
        if (!schoolOk)
            return new Result<bool> { Success = false, Data = false, Message = schoolErr, StatusCode = "400" };

        // Target user must exist
        var (userOk, userErr) = await ValidateUserExistsAsync(req.UserId);
        if (!userOk)
            return new Result<bool> { Success = false, Data = false, Message = userErr, StatusCode = "400" };

        // Ensure branch exists (optionally scope by SchoolId if your entity has that column)
        var branchQuery = _db.CompanyBranchLocations.AsQueryable()
            .Where(b => b.Id == req.BranchLocationId);
        // .Where(b => b.SchoolId == req.SchoolId); // uncomment if model supports SchoolId

        var branch = await branchQuery.FirstOrDefaultAsync(ct);
        if (branch == null)
            return new Result<bool> { Success = false, Data = false, Message = "Branch not found.", StatusCode = "404" };

        // Find assignment
        var assign = await _db.EmployeeBranchAssignments
            .FirstOrDefaultAsync(a => a.UserId == req.UserId && a.BranchLocationId == req.BranchLocationId, ct);

        if (assign == null)
            return new Result<bool> { Success = false, Data = false, Message = "This user is not assigned to the specified branch.", StatusCode = "404" };

        _db.EmployeeBranchAssignments.Remove(assign);
        await _db.SaveChangesAsync(ct);

        return new Result<bool> { Success = true, Data = true, Message = "User unassigned from branch.", StatusCode = "200" };
    }

    public async Task<Result<int>> UnassignAllFromBranchAsync(int branchId, int schoolId, Guid adminId, CancellationToken ct = default)
    {
        _logger.LogInformation("UnassignAllFromBranch requested by AdminId: {AdminId} for SchoolId: {SchoolId}, BranchId: {BranchId}",
            adminId, schoolId, branchId);

        // Admin must be hrms_admin
        var (adminOk, adminErr) = await ValidateAdminWithRolesAsync(adminId);
        if (!adminOk)
            return new Result<int> { Success = false, Data = 0, Message = adminErr, StatusCode = "403" };

        // School must exist
        var (schoolOk, schoolErr) = await ValidateSchoolExistsAsync(schoolId);
        if (!schoolOk)
            return new Result<int> { Success = false, Data = 0, Message = schoolErr, StatusCode = "400" };

        // Ensure branch exists (optionally scope by SchoolId if your entity has that column)
        var branchQuery = _db.CompanyBranchLocations.AsQueryable()
            .Where(b => b.Id == branchId);
        // .Where(b => b.SchoolId == schoolId); // uncomment if model supports SchoolId

        var branch = await branchQuery.FirstOrDefaultAsync(ct);
        if (branch == null)
            return new Result<int> { Success = false, Data = 0, Message = "Branch not found.", StatusCode = "404" };

        // Gather assignments
        var assignments = await _db.EmployeeBranchAssignments
            .Where(a => a.BranchLocationId == branchId)
            .ToListAsync(ct);

        if (assignments.Count == 0)
            return new Result<int> { Success = true, Data = 0, Message = "No users were assigned to this branch.", StatusCode = "200" };

        _db.EmployeeBranchAssignments.RemoveRange(assignments);
        var removed = await _db.SaveChangesAsync(ct);

        // SaveChanges returns affected state entries (could be > assignments.Count if other tracked entities),
        // so report the actual number of assignments removed:
        var count = assignments.Count;

        return new Result<int> { Success = true, Data = count, Message = "All users unassigned from branch.", StatusCode = "200" };
    }

    public async Task<Result<List<BranchFenceDto>>> ListBranchesAsync(int schoolId, Guid adminId, CancellationToken ct = default)
    {
        _logger.LogInformation("ListBranches requested by AdminId: {AdminId} for SchoolId: {SchoolId}", adminId, schoolId);

        var (adminOk, adminErr) = await ValidateAdminWithRolesAsync(adminId);
        if (!adminOk)
            return new Result<List<BranchFenceDto>> { Success = false, Data = new(), Message = adminErr, StatusCode = "403" };

        var (schoolOk, schoolErr) = await ValidateSchoolExistsAsync(schoolId);
        if (!schoolOk)
            return new Result<List<BranchFenceDto>> { Success = false, Data = new(), Message = schoolErr, StatusCode = "400" };


        var list = await _db.CompanyBranchLocations.AsNoTracking()
            .Where(b => b.Active /* && b.SchoolId == schoolId */) // add SchoolId filter when the column exists
            .Select(b => new BranchFenceDto
            {
                BranchId = b.Id,
                Name = b.Name,
                Lat = b.Lat,
                Lon = b.Lon,
                Radius = b.Radius,
                SchoolId = schoolId
            })
            .ToListAsync(ct);

        return new Result<List<BranchFenceDto>> { Success = true, Data = list, Message = "OK", StatusCode = "200" };
    }

    public async Task<Result<bool>> AssignBranchAsync(AssignBranchRequest req, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "AssignBranch requested by AdminId: {AdminId} for SchoolId: {SchoolId}, UserId: {UserId}, BranchId: {BranchLocationId}, BulkCount: {BulkCount}",
            req.AdminId, req.SchoolId, req.UserId, req.BranchLocationId, req.UserId?.Count ?? 0);

        // --- Admin must be hrms_admin
        var (adminOk, adminErr) = await ValidateAdminWithRolesAsync(req.AdminId);
        if (!adminOk)
            return new Result<bool> { Success = false, Data = false, Message = adminErr, StatusCode = "403" };

        // --- Target branch must exist and be active (optionally scope to school)
        var branch = await _db.CompanyBranchLocations.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == req.BranchLocationId && b.Active /* && b.SchoolId == req.SchoolId */, ct);

        if (branch == null)
            return new Result<bool> { Success = false, Data = false, Message = "Branch not found or inactive.", StatusCode = "404" };

        // --- Normalize user IDs (support single + bulk)
        var userIds = new List<Guid>();
        if (req.UserId != null && req.UserId.Count > 0) userIds.AddRange(req.UserId);
        //if (req.UserId.HasValue) userIds.Add(req.UserId.Value);
        
        userIds = userIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (userIds.Count == 0)
            return new Result<bool> { Success = false, Data = false, Message = "No valid user IDs provided.", StatusCode = "400" };

        // --- Preload existing assignments
        var existing = await _db.EmployeeBranchAssignments
            .Where(a => userIds.Contains(a.UserId))
            .ToListAsync(ct);
        var existingByUser = existing.ToDictionary(a => a.UserId, a => a);

        int created = 0, updated = 0, skippedInvalid = 0;
        var invalid = new List<Guid>();

        foreach (var uid in userIds)
        {
            // Validate user exists in SMS (or your user store)
            var (userOk, _) = await ValidateUserExistsAsync(uid);
            if (!userOk)
            {
                skippedInvalid++;
                invalid.Add(uid);
                continue;
            }

            if (!existingByUser.TryGetValue(uid, out var assign))
            {
                assign = new EmployeeBranchAssignment
                {
                    UserId = uid,
                    BranchLocationId = req.BranchLocationId,
                    AssignedAtUtc = DateTime.UtcNow
                };
                _db.EmployeeBranchAssignments.Add(assign);
                created++;
            }
            else
            {
                if (assign.BranchLocationId != req.BranchLocationId)
                {
                    assign.BranchLocationId = req.BranchLocationId;
                    assign.AssignedAtUtc = DateTime.UtcNow;
                    _db.EmployeeBranchAssignments.Update(assign);
                    updated++;
                }
            }
        }

        await _db.SaveChangesAsync(ct);

        var msg = skippedInvalid == 0
            ? $"Branch assigned. Created: {created}, Updated: {updated}."
            : $"Branch assigned with some skips. Created: {created}, Updated: {updated}, Skipped invalid: {skippedInvalid} ({string.Join(",", invalid)})";

        // Data=true if anything was created/updated
        return new Result<bool>
        {
            Success = true,
            Data = (created + updated) > 0,
            Message = msg,
            StatusCode = "200"
        };
    }


    public async Task<Result<BranchFenceDto>> GetBranchByUserAsync(Guid userId, int schoolId, Guid adminId, CancellationToken ct = default)
    {
        _logger.LogInformation("GetBranchByUser requested by AdminId: {AdminId} for SchoolId: {SchoolId}, Target UserId: {UserId}",
            adminId, schoolId, userId);

        // Allow Punch service or admin; here we only validate if adminId is provided (non-empty)
        if (adminId != Guid.Empty)
        {   
            var (adminOk, adminErr) = await ValidateAdminWithRolesAsync(adminId);
            if (!adminOk)
                return new Result<BranchFenceDto> { Success = false, Message = adminErr, StatusCode = "403" };
        }

        var query =
            from a in _db.EmployeeBranchAssignments.AsNoTracking()
            join b in _db.CompanyBranchLocations.AsNoTracking() on a.BranchLocationId equals b.Id
            where a.UserId == userId && b.Active 
            select new BranchFenceDto
            {
                BranchId = b.Id,
                Name = b.Name,
                Lat = b.Lat,
                Lon = b.Lon,
                Radius = b.Radius,
                SchoolId = schoolId
            };

        var dto = await query.FirstOrDefaultAsync(ct);
        if (dto == null)
            return new Result<BranchFenceDto> { Success = false, Message = "Branch not assigned.", StatusCode = "404" };

        return new Result<BranchFenceDto> { Success = true, Data = dto, Message = "OK", StatusCode = "200" };
    }

    public async Task<Result<List<AssignableUserDto>>> ListActiveUsersWithBranchAsync(int schoolId, CancellationToken ct = default)
    {
        _logger.LogInformation("GeoFence.ListActiveUsersWithBranch schoolId={SchoolId}", schoolId);

        try
        {
            // 1) Fetch Active users from SMS
            var usersRes = await _userClient.GetAsync<Result<List<UserResponse>>>(
                $"{ApiConstants.GetAllUsers}/{schoolId}?statusFilter=0"); // you already use this pattern elsewhere
            var users = usersRes?.Data ?? new List<UserResponse>();
            var active = users.Where(u => u.Id.HasValue && u.Status == UserStatus.Active).ToList();

            if (active.Count == 0)
            {
                return new Result<List<AssignableUserDto>>
                {
                    Success = true,
                    Data = new(),
                    Message = "No active users found for this school.",
                    StatusCode = "200"
                };
            }

            var ids = active.Select(u => u.Id!.Value).Distinct().ToList();

            // 2) Preload branch assignments (left-join behavior)
            var assigns = await _db.EmployeeBranchAssignments
                .AsNoTracking()
                .Include(a => a.Branch) // to get Branch.Name
                .Where(a => ids.Contains(a.UserId))
                .ToListAsync(ct);

            var assignMap = assigns
                .GroupBy(a => a.UserId)
                .ToDictionary(g => g.Key, g => g
                    .OrderByDescending(x => x.AssignedAtUtc)
                    .FirstOrDefault()); // latest if multiple

            // 3) Project
            var rows = active.Select(u =>
            {
                var uid = u.Id!.Value;
                assignMap.TryGetValue(uid, out var a);
                var branchName = a?.Branch?.Name; // null if no assignment or Branch missing

                return new AssignableUserDto
                {
                    UserId = uid,
                    EmployeeId = u.employeeId,
                    FirstName = u.FirstName,
                    MiddleName = u.MiddleName ?? "",
                    LastName = u.LastName,
                    ProfileImageName = u.ProfileImageName,
                    BranchName = branchName
                };
            }).ToList();

            return new Result<List<AssignableUserDto>>
            {
                Success = true,
                Data = rows,
                Message = "Active users with branch loaded.",
                StatusCode = "200"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ListActiveUsersWithBranchAsync failed - schoolId={SchoolId}", schoolId);
            return new Result<List<AssignableUserDto>>
            {
                Success = false,
                Data = new(),
                Message = "Error fetching users.",
                StatusCode = "500",
                Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
            };
        }
    }

    public async Task<Result<List<AssignableUserDto>>> ListHomeLocationUsersAsync(int schoolId, CancellationToken ct = default)
    {
        _logger.LogInformation("GeoFence.ListHomeLocationUsers schoolId={SchoolId}", schoolId);

        try
        {
            // 1) Fetch Active users from SMS
            var usersRes = await _userClient.GetAsync<Result<List<UserResponse>>>(
                $"{ApiConstants.GetAllUsers}/{schoolId}?statusFilter=0");
            var users = usersRes?.Data ?? new List<UserResponse>();
            var active = users.Where(u => u.Id.HasValue && u.Status == UserStatus.Active).ToList();

            if (active.Count == 0)
            {
                return new Result<List<AssignableUserDto>>
                {
                    Success = true,
                    Data = new(),
                    Message = "No active users found for this school.",
                    StatusCode = "200"
                };
            }

            var ids = active.Select(u => u.Id!.Value).Distinct().ToList();

            // 2) Pull geofence rows for these users (home set is lat/lon present)
            var fences = await _db.EmployeeGeoFences
                .AsNoTracking()
                .Where(f => ids.Contains(f.UserId) && f.HomeLat.HasValue && f.HomeLon.HasValue)
                .ToListAsync(ct);

            if (fences.Count == 0)
            {
                return new Result<List<AssignableUserDto>>
                {
                    Success = true,
                    Data = new(),
                    Message = "No users have Home Location set.",
                    StatusCode = "200"
                };
            }

            // Latest fence per user (by UpdatedAtUtc)
            var fenceMap = fences
                .GroupBy(f => f.UserId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.UpdatedAtUtc).First()
                );

            var homeSetIds = fenceMap.Keys.ToList();

            // 3) Preload branch for these users
            var assigns = await _db.EmployeeBranchAssignments
                .AsNoTracking()
                .Include(a => a.Branch)
                .Where(a => homeSetIds.Contains(a.UserId))
                .ToListAsync(ct);

            var assignMap = assigns
                .GroupBy(a => a.UserId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.AssignedAtUtc).FirstOrDefault()
                );

            // 4) Project only users whose home is set
            var homeUsers = active.Where(u => u.Id.HasValue && homeSetIds.Contains(u.Id!.Value)).ToList();

            var rows = homeUsers.Select(u =>
            {
                var uid = u.Id!.Value;
                assignMap.TryGetValue(uid, out var a);
                var branchName = a?.Branch?.Name; // null if not assigned
                var fence = fenceMap[uid];        // guaranteed exists

                return new AssignableUserDto
                {
                    UserId = uid,
                    EmployeeId = u.employeeId,
                    FirstName = u.FirstName,
                    MiddleName = u.MiddleName ?? "",
                    LastName = u.LastName,
                    ProfileImageName = u.ProfileImageName,

                    // NEW: home location from EmployeeGeoFences
                    HomeLat = fence.HomeLat,
                    HomeLon = fence.HomeLon,
                    HomeRadius = fence.HomeRadius
                };
            }).ToList();

            return new Result<List<AssignableUserDto>>
            {
                Success = true,
                Data = rows,
                Message = "Home-Location-set users with branch and home coordinates.",
                StatusCode = "200"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ListHomeLocationUsersAsync failed - schoolId={SchoolId}", schoolId);
            return new Result<List<AssignableUserDto>>
            {
                Success = false,
                Data = new(),
                Message = "Error fetching users.",
                StatusCode = "500",
                Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
            };
        }
    }


}
