using HRMS.Entity.DTO.Adhoc;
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
    public class AdhocService : IAdhocService
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<AdhocService> _logger;
    private readonly IGenericUserClientRepository _userClient;

    public AdhocService(
        ApplicationDbContext db,
        ILogger<AdhocService> logger,
        IGenericUserClientRepository userClient)
    {
        _db = db;
        _logger = logger;
        _userClient = userClient;
    }

    private static AdhocDto Map(Adhoc a) => new()
    {
        Id = a.Id,
        UserId = a.UserId,
        SchoolId = a.SchoolId,
        CmpType = a.CmpType,
        AdhocEarningId = a.AdhocEarningId,
        EarningName = a.AdhocEarning?.ComponentName,
        AdhocDeductionId = a.AdhocDeductionId,
        DeductionName = a.AdhocDeduction?.ComponentName,
        Amount = a.Amount,
        CreatedDate = a.CreatedDate,
        Year = a.Year,
        Month = a.Month
    };
        // ---- helpers ---------------------------------------------------------

        private static AdhocDto WithUser(AdhocDto dto, UserResponse? user)
        {
            if (user is null) return dto;

            dto.employeeId = user.employeeId; 
            dto.FirstName = user.FirstName;
            dto.MiddleName = user.MiddleName;
            dto.LastName = user.LastName;
            return dto;
        }

        private async Task<UserResponse?> FetchUserAsync(Guid userId)
        {
            try
            {
                var res = await _userClient.GetAsync<Result<UserResponse>>(
                    $"{ApiConstants.GetUserDetails}/{userId}");

                return (res?.Success == true) ? res.Data : null;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Adhoc: failed to fetch user details for {UserId}", userId);
                return null;
            }
        }

        private async Task<(bool Ok, string Message)> AssertHrmsAdminAsync(Guid? adminId, int? schoolId)
        {
            if (adminId is null || adminId == Guid.Empty)
                return (false, "AdminId is required.");

            var res = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{adminId}");
            if (res is null || !res.Success || res.Data is null)
                return (false, "Admin user not found in SMS.");

            var roles = res.Data.Roles ?? new List<string>();

            // Allow any of these roles (case-insensitive)
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "hrms_admin",
                    "super_admin",
                    "it_head"
                };

            var hasAccess = roles.Any(r => allowed.Contains(r));
            if (!hasAccess)
                return (false, "Only hrms_admin, super_admin, or it_head users are allowed to perform this action.");

            if (schoolId.HasValue && res.Data.SchoolId != schoolId.Value)
                return (false, "Admin does not belong to the specified SchoolId.");

            return (true, "");
        }

        private static (int Year, int Month, DateTime Created) NormalizeMonth(DateTime? created, int? year, int? month)
        {
            if (created.HasValue)
            {
                var d = created.Value;
                var first = new DateTime(d.Year, d.Month, 1, 0, 0, 0, DateTimeKind.Utc);
                return (first.Year, first.Month, first);
            }

            if (year.HasValue && month.HasValue)
            {
                var first = new DateTime(year.Value, month.Value, 1, 0, 0, 0, DateTimeKind.Utc);
                return (year.Value, month.Value, first);
            }

            var now = DateTime.UtcNow;
            var current = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            return (current.Year, current.Month, current);
        }


        private async Task ValidateComponentExistsAsync(AdhocComponentType type, int componentId, CancellationToken ct = default)
        {
            if (type == AdhocComponentType.Earning)
            {
                var exists = await _db.Set<AdhocEarning>().AnyAsync(e => e.Id == componentId, ct);
                if (!exists) throw new ArgumentException("Referenced Earning component does not exist.", nameof(componentId));
            }
            else
            {
                var exists = await _db.Set<AdhocDeduction>().AnyAsync(d => d.Id == componentId, ct);
                if (!exists) throw new ArgumentException("Referenced Deduction component does not exist.", nameof(componentId));
            }
        }

        // ---- queries ---------------------------------------------------------

        public async Task<Result<IEnumerable<AdhocDto>>> GetBySchoolAsync(
            int schoolId, int? year = null, int? month = null, AdhocComponentType? type = null)
        {
            if (schoolId <= 0)
                return new() { Success = false, Message = "schoolId is required.", StatusCode = "422" };

            _logger.LogInformation("Adhoc.GetBySchool: school={SchoolId}, y={Year}, m={Month}, type={Type}",
                schoolId, year, month, type);

            try
            {
                // 1) Read adhoc rows from HRMS
                var q = _db.Adhocs
                    .Include(x => x.AdhocEarning)
                    .Include(x => x.AdhocDeduction)
                    .AsNoTracking()
                    .Where(x => x.SchoolId == schoolId);

                if (year.HasValue) q = q.Where(x => x.Year == year.Value);
                if (month.HasValue) q = q.Where(x => x.Month == month.Value);
                if (type.HasValue) q = q.Where(x => x.CmpType == type.Value);

                var entities = await q
                    .OrderByDescending(x => x.Year)
                    .ThenByDescending(x => x.Month)
                    .ThenBy(x => x.Id)
                    .ToListAsync();

                if (entities.Count == 0)
                {
                    return new()
                    {
                        Success = true,
                        Data = Array.Empty<AdhocDto>(),
                        Message = "Adhoc entries fetched",
                        StatusCode = "200"
                    };
                }

                // 2) Fetch users from SMS for enrichment
                Result<List<UserResponse>>? usersRes = null;
                try
                {
                    usersRes = await _userClient.GetAsync<Result<List<UserResponse>>>(
                        $"{ApiConstants.GetAllUsers}/{schoolId}");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Adhoc.GetBySchool: failed fetching users for school={SchoolId}. Proceeding without names.",
                        schoolId);
                }

                var users = (usersRes?.Success == true && usersRes.Data != null)
                    ? usersRes.Data
                    : new List<UserResponse>();

                // Build a lookup by Guid UserId
                var usersById = new Dictionary<Guid, UserResponse>();
                foreach (var u in users)
                {
                    // handles nullable/non-nullable Id safely
                    if (u?.Id is Guid g && g != Guid.Empty)
                        usersById[g] = u;
                }

                // 3) Map entities -> DTOs with user enrichment
                var data = entities.Select(a =>
                {
                    usersById.TryGetValue(a.UserId, out var u);

                    return new AdhocDto
                    {
                        Id = a.Id,
                        SchoolId = a.SchoolId,
                        UserId = a.UserId,

                        // enrichment
                        employeeId = u?.employeeId,    // adjust type if EmployeeId is numeric
                        FirstName = u?.FirstName,
                        MiddleName = u?.MiddleName,    // keep null if missing
                        LastName = u?.LastName,

                        CmpType = a.CmpType,
                        AdhocEarningId = a.AdhocEarningId,
                        EarningName = a.AdhocEarning?.ComponentName,
                        AdhocDeductionId = a.AdhocDeductionId,
                        DeductionName = a.AdhocDeduction?.ComponentName,
                        Amount = a.Amount,
                        CreatedDate = a.CreatedDate,
                        Year = a.Year,
                        Month = a.Month
                    };
                }).ToList();

                return new()
                {
                    Success = true,
                    Data = data,
                    Message = "Adhoc entries fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Adhoc.GetBySchool failed for school={SchoolId}", schoolId);
                return new()
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to fetch Adhoc entries",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<IEnumerable<AdhocDto>>> GetByUserAsync(Guid userId, int schoolId, int? year, int? month)
        {
            _logger.LogInformation("Fetching Adhoc entries for User {UserId}, School {SchoolId}, Year {Year}, Month {Month}", userId, schoolId, year, month);

            if (schoolId <= 0)
                return new() { Success = false, Message = "schoolId is required.", StatusCode = "422" };

            try
            {
                var query = _db.Adhocs
                    .Include(x => x.AdhocEarning)
                    .Include(x => x.AdhocDeduction)
                    .Where(x => x.UserId == userId && x.SchoolId == schoolId);   // ✅ scoped by school

                if (year.HasValue) query = query.Where(x => x.Year == year.Value);
                if (month.HasValue) query = query.Where(x => x.Month == month.Value);

                var list = await query.OrderByDescending(x => x.Year).ThenByDescending(x => x.Month).ThenBy(x => x.Id).ToListAsync();

                return new()
                {
                    Success = true,
                    Data = list.Select(Map).ToList(),
                    Message = "Adhoc entries fetched successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching Adhoc entries for User {UserId}", userId);
                return new()
                {
                    Success = false,
                    Message = "Failed to fetch Adhoc entries",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<AdhocDto>> CreateAsync(AdhocCreateDto dto)
        {
            _logger.LogInformation("Adhoc.Create: user={UserId}, type={Type}, admin={AdminId}, school={SchoolId}",
                dto.UserId, dto.CmpType, dto.AdminId, dto.SchoolId);

            // 1) Require schoolId explicitly
            if (dto.SchoolId <= 0)
                return new() { Success = false, Message = "schoolId is required.", StatusCode = "422" };

            // 2) Validate user exists in SMS (no auto-fill of school)
            try
            {
                var userRes = await _userClient.GetAsync<Result<UserResponse>>(
                    $"{ApiConstants.GetUserDetails}/{dto.UserId}");
                if (userRes is null || !userRes.Success || userRes.Data is null)
                {
                    _logger.LogWarning("Adhoc.Create: user {UserId} not found in SMS", dto.UserId);
                    return new Result<AdhocDto>
                    {
                        Success = false,
                        Message = "User not found in SMS.",
                        StatusCode = "404",
                        Errors = new List<Errors> { new() { ErrorMessage = "User does not exist" } }
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Adhoc.Create: error while checking user {UserId} in SMS", dto.UserId);
                return new Result<AdhocDto>
                {
                    Success = false,
                    Message = "Failed to validate user from SMS.",
                    StatusCode = "502",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }

            // 3) Admin must be HRMS admin (and optionally belong to this school)
            var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId);
            if (!adminCheck.Ok)
                return new()
                {
                    Success = false,
                    Message = adminCheck.Message,
                    StatusCode = "403",
                    Errors = new List<Errors> { new() { ErrorMessage = adminCheck.Message } }
                };

            // 4) Validate component id based on type
            if (dto.CmpType == AdhocComponentType.Earning)
            {
                if (!dto.AdhocEarningId.HasValue)
                    return new() { Success = false, Message = "AdhocEarningId is required for Earning.", StatusCode = "422" };
                await ValidateComponentExistsAsync(AdhocComponentType.Earning, dto.AdhocEarningId.Value);
            }
            else // Deduction
            {
                if (!dto.AdhocDeductionId.HasValue)
                    return new() { Success = false, Message = "AdhocDeductionId is required for Deduction.", StatusCode = "422" };
                await ValidateComponentExistsAsync(AdhocComponentType.Deduction, dto.AdhocDeductionId.Value);
            }

            var (y, m, created) = NormalizeMonth(dto.CreatedDate, dto.Year, dto.Month);

            try
            {
                var entity = new Adhoc
                {
                    UserId = dto.UserId,
                    SchoolId = dto.SchoolId,
                    CmpType = dto.CmpType,
                    Amount = dto.Amount,
                    CreatedDate = created,
                    Year = y,
                    Month = m
                };

                if (dto.CmpType == AdhocComponentType.Earning)
                {
                    entity.AdhocEarningId = dto.AdhocEarningId!.Value;
                    entity.AdhocDeductionId = null;
                }
                else
                {
                    entity.AdhocDeductionId = dto.AdhocDeductionId;
                }

                _db.Adhocs.Add(entity);
                await _db.SaveChangesAsync();

                await _db.Entry(entity).Reference(x => x.AdhocEarning).LoadAsync();
                await _db.Entry(entity).Reference(x => x.AdhocDeduction).LoadAsync();

                var resultDto = Map(entity);
                var user = await FetchUserAsync(entity.UserId);
                resultDto = WithUser(resultDto, user);

                return new Result<AdhocDto>
                {
                    Success = true,
                    Data = resultDto,
                    Message = "Adhoc created successfully",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Adhoc.Create failed for user={UserId}", dto.UserId);
                return new Result<AdhocDto>
                {
                    Success = false,
                    Message = "Failed to create Adhoc.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }
        public async Task<Result<AdhocDto?>> UpdateAsync(int id, AdhocUpdateDto dto)
        {
            _logger.LogInformation("Updating Adhoc entry {Id}", id);

            try
            {
                var entity = await _db.Adhocs
                    .Include(x => x.AdhocEarning)
                    .Include(x => x.AdhocDeduction)
                    .FirstOrDefaultAsync(x => x.Id == id);

                if (entity == null)
                    return new() { Success = false, Data = null, Message = "Adhoc entry not found", StatusCode = "404" };

                // Require school and ensure same-school
                if (dto.SchoolId <= 0)
                    return new() { Success = false, Data = null, Message = "schoolId is required.", StatusCode = "422" };
                if (dto.SchoolId != entity.SchoolId)
                    return new() { Success = false, Data = null, Message = "Mismatched SchoolId.", StatusCode = "403" };

                // Admin must be allowed
                var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId);
                if (!adminCheck.Ok)
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = adminCheck.Message,
                        StatusCode = "403",
                        Errors = new List<Errors> { new() { ErrorMessage = adminCheck.Message } }
                    };

               
                var wantsTypeChange = dto.AdhocEarningId.HasValue || dto.AdhocDeductionId.HasValue;
                var newType = wantsTypeChange ? dto.CmpType : entity.CmpType;  

                var (y, m, created) = NormalizeMonth(
                    dto.CreatedDate ?? entity.CreatedDate,
                    dto.Year ?? entity.Year,
                    dto.Month ?? entity.Month);

                // Decide new component id
                int? newComponentId = newType == AdhocComponentType.Earning
                    ? (dto.AdhocEarningId ?? entity.AdhocEarningId)
                    : (dto.AdhocDeductionId ?? entity.AdhocDeductionId);

                // Validate component presence according to type
                if (newType == AdhocComponentType.Earning && !newComponentId.HasValue)
                    return new Result<AdhocDto?> { Success = false, Data = null, Message = "AdhocEarningId is required for Earning.", StatusCode = "422" };
                if (newType == AdhocComponentType.Deduction && !newComponentId.HasValue)
                    return new Result<AdhocDto?> { Success = false, Data = null, Message = "AdhocDeductionId is required for Deduction.", StatusCode = "422" };

                // Optional: verify referenced component exists
                if (newType == AdhocComponentType.Earning)
                    await ValidateComponentExistsAsync(AdhocComponentType.Earning, newComponentId!.Value);
                else
                    await ValidateComponentExistsAsync(AdhocComponentType.Deduction, newComponentId!.Value);

                // Duplicate check (exclude self), same month/year only
                bool duplicate = await _db.Adhocs.AnyAsync(a =>
                    a.Id != id &&
                    a.UserId == entity.UserId &&
                    a.CmpType == newType &&
                    a.Year == y && a.Month == m &&
                    a.Amount == (dto.Amount) &&                                           // dto.Amount is decimal (non-nullable)
                    ((newType == AdhocComponentType.Earning && a.AdhocEarningId == newComponentId) ||
                     (newType == AdhocComponentType.Deduction && a.AdhocDeductionId == newComponentId)));

                if (duplicate)
                {
                    return new Result<AdhocDto?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Duplicate entry exists for this user and component in the same month/year.",
                        StatusCode = "409"
                    };
                }

                // Apply changes
                entity.CmpType = newType;
                entity.Year = y;
                entity.Month = m;
                entity.CreatedDate = created;

                if (newType == AdhocComponentType.Earning)
                {
                    entity.AdhocEarningId = newComponentId!.Value;   // entity needs int
                    entity.AdhocDeductionId = null;
                }
                else
                {
                    entity.AdhocDeductionId = newComponentId;        // nullable OK
                                                                     // entity.AdhocEarningId remains as is, or set to a default if your schema requires
                }

                // Amount is non-nullable in UpdateDto, so we always apply it
                entity.Amount = dto.Amount;

                await _db.SaveChangesAsync();

                // refresh nav props
                await _db.Entry(entity).Reference(x => x.AdhocEarning).LoadAsync();
                await _db.Entry(entity).Reference(x => x.AdhocDeduction).LoadAsync();

                return new Result<AdhocDto?>
                {
                    Success = true,
                    Data = Map(entity),
                    Message = "Adhoc entry updated successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating Adhoc entry {Id}", id);
                return new Result<AdhocDto?>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to update Adhoc entry",
                    StatusCode = "500",
                    Errors = new List<Errors> { new Errors { ErrorMessage = ex.Message } }
                };
            }
        }



        public async Task<Result<bool>> DeleteAsync(int id, int schoolId)
        {
            _logger.LogInformation("Deleting Adhoc entry {Id} for School {SchoolId}", id, schoolId);

            if (schoolId <= 0)
                return new() { Success = false, Data = false, Message = "schoolId is required.", StatusCode = "422" };

            try
            {
                var entity = await _db.Adhocs.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == schoolId); // ✅ scoped by school
                if (entity == null)
                    return new() { Success = false, Data = false, Message = "Adhoc entry not found for this school", StatusCode = "404" };

                _db.Adhocs.Remove(entity);
                await _db.SaveChangesAsync();

                _logger.LogInformation("Adhoc entry {Id} deleted successfully", id);

                return new() { Success = true, Data = true, Message = "Adhoc entry deleted successfully", StatusCode = "200" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting Adhoc entry {Id}", id);
                return new()
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to delete Adhoc entry",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }
    }
}
