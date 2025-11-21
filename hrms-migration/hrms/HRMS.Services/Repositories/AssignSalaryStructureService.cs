// AssignSalaryStructureService.cs
using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.AssignSalaryStructureDTO;
using HRMS.Entity.DTO.ReimbursementDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using iText.StyledXmlParser.Jsoup.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Linq;

namespace HRMS.Services.Repositories
{
    public class AssignSalaryStructureService : IAssignSalaryStructureService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<AssignSalaryStructureService> _logger;
        private readonly IGenericUserClientRepository _userClient;

        public AssignSalaryStructureService(
            ApplicationDbContext db,
            ILogger<AssignSalaryStructureService> logger,
            IGenericUserClientRepository userClient)
        {
            _db = db;
            _logger = logger;
            _userClient = userClient;
        }

        private static readonly DateTime MinEffectiveDate = new DateTime(2025, 1, 1);
        private static DateTime MaxEffectiveDate => DateTime.UtcNow.Date.AddYears(25);

        private static bool IsRealisticDate(DateTime d)
            => d.Date >= MinEffectiveDate && d.Date <= MaxEffectiveDate;

        private static bool IsRealisticRange(DateTime from, DateTime? to)
        {
            if (!IsRealisticDate(from)) return false;
            if (to.HasValue && !IsRealisticDate(to.Value)) return false;
            if (to.HasValue && to.Value.Date < from.Date) return false;
            return true;
        }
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


        private async Task<UserResponse?> FetchUserAsync(Guid userId)
        {
            try
            {
                var res = await _userClient.GetAsync<Result<UserResponse>>(
                    $"{ApiConstants.GetUserDetails}/{userId}");
                return (res?.Success == true) ? res.Data : null;
            }
            catch
            {
                return null;
            }
        }

        private static AssignSalaryStructureDto WithUser(AssignSalaryStructureDto dto, UserResponse? u)
        {
            if (u is null) return dto;
            dto.EmployeeId = u.employeeId;
            dto.FirstName = u.FirstName;
            dto.MiddleName = u.MiddleName;
            dto.LastName = u.LastName;
            dto.DepartmentName = u.DepartmentName;
            return dto;
        }
        private static AssignSalaryStructureDto Map(AssignSalaryStructure a) => new()
        {
            Id = a.Id,
            UserId = a.UserId,
            EmployeeId = a.employeeId,
            AdminId = a.AdminId,
            StructureId = a.StructureId,
            StructureName = a.Structure?.Name,
            EffectiveFrom = a.EffectiveFrom,
            IsActive = a.IsActive,
            CreatedAt = a.CreatedAt,
            Items = (a.Structure?.Items ?? Array.Empty<SalaryStructureItem>())
                .Select(i => new AssignedStructureItemDto
                {
                    ComponentId = i.ComponentId,
                    ComponentName = i.Component?.ComponentName,
                    Amount = i.Amount,
                    IsManual = i.IsManual
                })
                .ToList()
        };

        public async Task<Result<BulkAssignSalaryStructureResponseDto>> BulkAssignAsync( BulkAssignSalaryStructureCreateDto bulkDto, int schoolId)
        {
            _logger.LogInformation("AssignSS.BulkAssign: starting bulk assignment for school={SchoolId}, count={Count}",
                schoolId, bulkDto.Assignments.Count);

            var response = new BulkAssignSalaryStructureResponseDto();

            try
            {
                // Validate users exist in SMS
                var userResult = await _userClient.GetAsync<Result<IEnumerable<UserResponse>>>(
                    $"{ApiConstants.GetAllUsers}/{schoolId}");

                if (userResult is null || !userResult.Success || userResult.Data is null)
                {
                    return new Result<BulkAssignSalaryStructureResponseDto>
                    {
                        Success = false,
                        Message = "Failed to fetch users from SMS Base API",
                        StatusCode = "502",
                        Errors = userResult?.Errors
                    };
                }

                var validUserIds = userResult.Data.Where(u => u.Id.HasValue).Select(u => u.Id!.Value).ToHashSet();

                foreach (var dto in bulkDto.Assignments)
                {
                   
                    var single = new AssignSalaryStructureCreateDto
                    {
                        UserId = dto.UserId,
                        StructureId = dto.StructureId,
                        AdminId = dto.AdminId,
                        SchoolId = schoolId,
                        EffectiveFrom = dto.EffectiveFrom,
                        ClosePreviousActive = dto.ClosePreviousActive
                    };

                    try
                    {
                        var result = await CreateAsync(single);  
                        if (result.Success && result.Data != null)
                        {
                            response.SuccessAssignments.Add(result.Data);
                        }
                        else
                        {
                            response.FailedAssignments.Add(new BulkAssignErrorDto
                            {
                                UserId = single.UserId,
                                ErrorMessage = result.Message ?? "Unknown error",
                                ErrorCode = int.TryParse(result.StatusCode, out var c) ? c : 500
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "AssignSS.BulkAssign: exception for user {UserId}", single.UserId);
                        response.FailedAssignments.Add(new BulkAssignErrorDto
                        {
                            UserId = single.UserId,
                            ErrorMessage = ex.Message,
                            ErrorCode = 500
                        });
                    }
                }

                var allSucceeded = response.FailedAssignments.Count == 0;
                return new Result<BulkAssignSalaryStructureResponseDto>
                {
                    Success = allSucceeded,
                    Data = response,
                    Message = allSucceeded ? "All assignments completed" : "Bulk assignment completed with errors",
                    StatusCode = allSucceeded ? "200" : "207"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AssignSS.BulkAssign: fatal error for school {SchoolId}", schoolId);
                return new Result<BulkAssignSalaryStructureResponseDto>
                {
                    Success = false,
                    Message = "Unexpected error during bulk assignment",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        public async Task<Result<AssignSalaryStructureDto>> CreateAsync(AssignSalaryStructureCreateDto dto)
        {
            _logger.LogInformation("AssignSS.Create: user={UserId}, structure={StructureId}, school={SchoolId}, closePrev={ClosePrev}",
                dto.UserId, dto.StructureId, dto.SchoolId, dto.ClosePreviousActive);

            // --- basic guards ---
            if (dto.UserId == Guid.Empty) return new() { Success = false, Message = "UserId is required.", StatusCode = "422" };
            if (dto.StructureId <= 0) return new() { Success = false, Message = "StructureId is required.", StatusCode = "422" };
            if (dto.SchoolId <= 0) return new() { Success = false, Message = "SchoolId is required.", StatusCode = "422" };

            try
            {
                var structure = await _db.SalaryStructures
                    .Include(s => s.Items).ThenInclude(i => i.Component)
                    .FirstOrDefaultAsync(s => s.Id == dto.StructureId);

                if (structure is null)
                    return new() { Success = false, Message = $"SalaryStructure {dto.StructureId} not found.", StatusCode = "404" };

                if (structure.SchoolId != dto.SchoolId)
                    return new() { Success = false, Message = "Structure does not belong to the provided SchoolId.", StatusCode = "403" };

                // admin must be hrms_admin for this school
                if (!dto.AdminId.HasValue || dto.AdminId.Value == Guid.Empty)
                    return new() { Success = false, Message = "AdminId is required.", StatusCode = "422" };

                var adminCheck = await AssertHrmsAdminAsync(dto.AdminId.Value, dto.SchoolId);
                if (!adminCheck.Ok)
                    return new() { Success = false, Message = adminCheck.Message, StatusCode = "403" };

                // user must exist in SMS & belong to same school
                var user = await FetchUserAsync(dto.UserId);
                if (user is null)
                    return new() { Success = false, Message = "User not found in SMS.", StatusCode = "404" };
                if (user.SchoolId != dto.SchoolId)
                    return new() { Success = false, Message = "User is not part of this SchoolId.", StatusCode = "403" };

                // normalize EffectiveFrom
                var effectiveFrom = (dto.EffectiveFrom == default ? DateTime.UtcNow.Date : dto.EffectiveFrom.Date);

                // read active assignments upfront
                var active = await _db.AssignSalaryStructures
                    .Where(x => x.UserId == dto.UserId && x.IsActive)
                    .ToListAsync();

                // if there are active rows and caller didn't allow closing – block (existing behavior)
                if (active.Any() && !dto.ClosePreviousActive)
                    return new() { Success = false, Message = "User already has an active salary structure.", StatusCode = "409" };

                // If we reach here, either no active rows OR ClosePreviousActive == true.
                // Do everything atomically.
                using var tx = await _db.Database.BeginTransactionAsync();

                if (active.Any())
                {
                    // soft-close all current active rows
                    foreach (var a in active)
                    {
                        a.IsActive = false;
                        // If you have fields like EffectiveTo/ClosedAt/UpdatedAt, set them here.
                        // a.EffectiveTo = effectiveFrom.AddDays(-1);
                        // a.UpdatedAt   = DateTime.UtcNow;
                    }

                    _db.AssignSalaryStructures.UpdateRange(active);
                    await _db.SaveChangesAsync();
                }

                // create the new active assignment
                var entity = new AssignSalaryStructure
                {
                    UserId = dto.UserId,
                    StructureId = dto.StructureId,
                    AdminId = dto.AdminId!.Value,
                    EffectiveFrom = effectiveFrom,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                _db.AssignSalaryStructures.Add(entity);
                await _db.SaveChangesAsync();

                await tx.CommitAsync();

                // reload with includes for response
                entity = await _db.AssignSalaryStructures
                    .Include(a => a.Structure).ThenInclude(s => s.Items).ThenInclude(i => i.Component)
                    .FirstAsync(a => a.Id == entity.Id);

                var outDto = WithUser(Map(entity), user);

                _logger.LogInformation("AssignSS.Create: created id={Id} for user={UserId}", outDto.Id, outDto.UserId);

                return new()
                {
                    Success = true,
                    Data = outDto,
                    Message = active.Any()
                                ? "Previous active structure closed and new structure assigned successfully"
                                : "Salary structure assigned successfully",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AssignSS.Create: error for user {UserId}", dto.UserId);
                return new()
                {
                    Success = false,
                    Message = "Failed to assign salary structure",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }



        public async Task<Result<AssignSalaryStructureDto?>> GetByIdAsync(int id)
        {
            _logger.LogInformation("AssignSS.GetById: {Id}", id);
            try
            {
                var e = await _db.AssignSalaryStructures
                    .Include(a => a.Structure).ThenInclude(s => s.Items).ThenInclude(i => i.Component)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a => a.Id == id);

                return new Result<AssignSalaryStructureDto?>
                {
                    Success = e is not null,
                    Data = e is null ? null : Map(e),
                    Message = e is null ? "Assignment not found" : "Assignment fetched",
                    StatusCode = e is null ? "404" : "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AssignSS.GetById: error for id {Id}", id);
                return new Result<AssignSalaryStructureDto?>
                {
                    Success = false,
                    Message = "Failed to fetch assignment",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<AssignSalaryStructureDto?>> GetActiveByUserAsync(Guid userId)
        {
            _logger.LogInformation("AssignSS.GetActiveByUser: {UserId}", userId);
            try
            {
                var e = await _db.AssignSalaryStructures
                    .Include(a => a.Structure).ThenInclude(s => s.Items).ThenInclude(i => i.Component)
                    .AsNoTracking()
                    .OrderByDescending(a => a.EffectiveFrom)
                    .FirstOrDefaultAsync(a => a.UserId == userId && a.IsActive);

                return new Result<AssignSalaryStructureDto?>
                {
                    Success = e is not null,
                    Data = e is null ? null : Map(e),
                    Message = e is null ? "Active assignment not found" : "Active assignment fetched",
                    StatusCode = e is null ? "404" : "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AssignSS.GetActiveByUser: error for user {UserId}", userId);
                return new Result<AssignSalaryStructureDto?>
                {
                    Success = false,
                    Message = "Failed to fetch active assignment",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<IEnumerable<AssignSalaryStructureDto>>> GetHistoryByUserAsync(Guid userId)
        {
            _logger.LogInformation("AssignSS.GetHistoryByUser: {UserId}", userId);
            try
            {
                var list = await _db.AssignSalaryStructures
                    .Include(a => a.Structure).ThenInclude(s => s.Items).ThenInclude(i => i.Component)
                    .AsNoTracking()
                    .Where(a => a.UserId == userId)
                    .OrderByDescending(a => a.EffectiveFrom)
                    .ToListAsync();

                return new Result<IEnumerable<AssignSalaryStructureDto>>
                {
                    Success = true,
                    Data = list.Select(Map),
                    Message = "History fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AssignSS.GetHistoryByUser: error for user {UserId}", userId);
                return new Result<IEnumerable<AssignSalaryStructureDto>>
                {
                    Success = false,
                    Message = "Failed to fetch history",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<IEnumerable<AssignSalaryStructureDto>>> GetByStructureAsync(int structureId)
        {
            _logger.LogInformation("AssignSS.GetByStructure: {StructureId}", structureId);
            try
            {
                var list = await _db.AssignSalaryStructures
                    .Include(a => a.Structure).ThenInclude(s => s.Items).ThenInclude(i => i.Component)
                    .AsNoTracking()
                    .Where(a => a.StructureId == structureId)
                    .OrderByDescending(a => a.EffectiveFrom)
                    .ToListAsync();

                return new Result<IEnumerable<AssignSalaryStructureDto>>
                {
                    Success = true,
                    Data = list.Select(Map),
                    Message = "Assignments fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AssignSS.GetByStructure: error for structure {StructureId}", structureId);
                return new Result<IEnumerable<AssignSalaryStructureDto>>
                {
                    Success = false,
                    Message = "Failed to fetch assignments",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<bool>> EndAsync(int id, DateTime effectiveTo)
        {
            _logger.LogInformation("AssignSS.End: {Id} -> {EffectiveTo}", id, effectiveTo);
            try
            {
                var e = await _db.AssignSalaryStructures.FirstOrDefaultAsync(a => a.Id == id);
                if (e is null)
                    return new() { Success = false, Data = false, Message = "Assignment not found", StatusCode = "404" };

                // Realistic range + ≥ EffectiveFrom
                if (!IsRealisticDate(effectiveTo) || effectiveTo.Date < e.EffectiveFrom.Date)
                    return new()
                    {
                        Success = false,
                        Data = false,
                        Message = $"EffectiveTo must be between {MinEffectiveDate:yyyy-MM-dd} and {MaxEffectiveDate:yyyy-MM-dd}, and ≥ EffectiveFrom.",
                        StatusCode = "422",
                        Errors = new List<Errors> { new() { ErrorMessage = "Invalid EffectiveTo" } }
                    };

                e.IsActive = false;
                await _db.SaveChangesAsync();

                return new() { Success = true, Data = true, Message = "Assignment ended", StatusCode = "204" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AssignSS.End: error for id {Id}", id);
                return new()
                {
                    Success = false,
                    Message = "Failed to end assignment",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        public async Task<Result<bool>> DeleteAsync(int id)
        {
            _logger.LogInformation("AssignSS.Delete: {Id}", id);
            try
            {
                var e = await _db.AssignSalaryStructures.FirstOrDefaultAsync(a => a.Id == id);
                if (e is null)
                    return new Result<bool> { Success = false, Data = false, Message = "Assignment not found", StatusCode = "404" };

                _db.AssignSalaryStructures.Remove(e);
                await _db.SaveChangesAsync();
                return new Result<bool> { Success = true, Data = true, Message = "Assignment deleted", StatusCode = "204" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AssignSS.Delete: error for id {Id}", id);
                return new Result<bool>
                {
                    Success = false,
                    Message = "Failed to delete assignment",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        public async Task<Result<IEnumerable<AssignSalaryStructureUserRowDto>>> GetUsersWithRulesBySchoolAsync(int schoolId)
        {
            _logger.LogInformation("AssignSS.SchoolList: {SchoolId}", schoolId);

            try
            {
                // 1) Bulk users from SMS
                var userResult = await _userClient.GetAsync<Result<IEnumerable<UserResponse>>>(
                    $"{ApiConstants.GetAllUsers}/{schoolId}");

                if (userResult is null || !userResult.Success)
                {
                    _logger.LogWarning("AssignSS.SchoolList: Base API failed for {SchoolId}", schoolId);
                    return new Result<IEnumerable<AssignSalaryStructureUserRowDto>>
                    {
                        Success = false,
                        Message = "Failed to retrieve users from Base API",
                        StatusCode = "502",
                        Errors = userResult?.Errors
                    };
                }

                var users = userResult.Data?.Where(u => u != null).ToList() ?? new List<UserResponse>();
                if (users.Count == 0)
                {
                    return new Result<IEnumerable<AssignSalaryStructureUserRowDto>>
                    {
                        Success = true,
                        Data = Array.Empty<AssignSalaryStructureUserRowDto>(),
                        Message = "No users found for this SchoolId",
                        StatusCode = "200"
                    };
                }

                var userIds = users
                    .Where(u => u.Id.HasValue)
                    .Select(u => u.Id!.Value)
                    .Distinct()
                    .ToList();

                // 2) Active salary-structure assignments
                var activeAssignments = await _db.AssignSalaryStructures
                    .Include(a => a.Structure)
                        .ThenInclude(s => s.Items)
                            .ThenInclude(i => i.Component)
                    .AsNoTracking()
                    .Where(a => a.IsActive && userIds.Contains(a.UserId))
                    .ToListAsync();

                var assignmentByUserId = activeAssignments.ToDictionary(a => a.UserId, a => a);

                // 3) Backfill missing employeeIds by calling GetUserDetails only when needed
                var needsDetailIds = users
                    .Where(u => u.Id.HasValue && string.IsNullOrWhiteSpace(u.employeeId))
                    .Select(u => u.Id!.Value)
                    .Distinct()
                    .ToList();

                var detailedById = new Dictionary<Guid, UserResponse>();
                if (needsDetailIds.Count > 0)
                {
                    // Fetch details in parallel to avoid N+1 latency (bounded by threadpool/HTTP client)
                    var detailTasks = needsDetailIds.Select(async uid =>
                    {
                        try
                        {
                            var det = await _userClient.GetAsync<Result<UserResponse>>(
                                $"{ApiConstants.GetUserDetails}/{uid}");
                            if (det?.Success == true && det.Data != null)
                            {
                                lock (detailedById) detailedById[uid] = det.Data;
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "AssignSS.SchoolList: GetUserDetails failed for {UserId}", uid);
                        }
                    });

                    await Task.WhenAll(detailTasks);
                }

                var activeUsers = users
                    .Where(u => u.Id.HasValue && u.Status == UserStatus.Active)
                    .ToList();

                // 4) Build response rows
                var rows = new List<AssignSalaryStructureUserRowDto>(activeUsers.Count);


                foreach (var u in activeUsers)
                {
                    //if (!u.Id.HasValue) continue;
                    var uid = u.Id!.Value;

                    // Prefer bulk user’s employeeId; otherwise backfilled detail’s employeeId
                    var employeeId = !string.IsNullOrWhiteSpace(u.employeeId)
                          ? u.employeeId
                           : (detailedById.TryGetValue(uid, out var det) ? det.employeeId : null);

                    // Names & other info – prefer bulk user; fall back to detail if bulk missing
                    var firstName = !string.IsNullOrWhiteSpace(u.FirstName)
                        ? u.FirstName
                        : (detailedById.TryGetValue(uid, out var detName1) ? detName1.FirstName : null);

                    var middleName = !string.IsNullOrWhiteSpace(u.MiddleName)
                        ? u.MiddleName
                        : (detailedById.TryGetValue(uid, out var detName2) ? detName2.MiddleName : null);

                    var lastName = !string.IsNullOrWhiteSpace(u.LastName)
                        ? u.LastName
                        : (detailedById.TryGetValue(uid, out var detName3) ? detName3.LastName : null);

                    var department = !string.IsNullOrWhiteSpace(u.DepartmentName)
                        ? u.DepartmentName
                        : (detailedById.TryGetValue(uid, out var detDept) ? detDept.DepartmentName : null);

                    var designation = !string.IsNullOrWhiteSpace(u.DesignationName)
                        ? u.DesignationName
                        : (detailedById.TryGetValue(uid, out var detDesig) ? detDesig.DesignationName : null);

                    var workLocationId = u.workLocationId != 0
                        ? u.workLocationId
                        : (detailedById.TryGetValue(uid, out var detWL) ? detWL.workLocationId : 0);

                    assignmentByUserId.TryGetValue(uid, out var assign);


                    rows.Add(new AssignSalaryStructureUserRowDto
                    {
                        UserId = uid,
                        EmployeeId = employeeId,                
                        FirstName = firstName ?? string.Empty,
                        MiddleName = middleName ?? string.Empty,
                        LastName = lastName ?? string.Empty,
                        Department = department ?? string.Empty,
                        Designation = designation ?? string.Empty,
                        EffectiveFrom = assign?.EffectiveFrom,
                        RulesApplied = assign?.Structure?.Name
                    });
                }

                return new Result<IEnumerable<AssignSalaryStructureUserRowDto>>
                {
                    Success = true,
                    Data = rows,
                    Message = "Users with rules fetched successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AssignSS.SchoolList: error for {SchoolId}", schoolId);
                return new Result<IEnumerable<AssignSalaryStructureUserRowDto>>
                {
                    Success = false,
                    Message = "Failed to fetch users with rules",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


    }
}
