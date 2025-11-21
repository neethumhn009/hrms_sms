using HRMS.Entity.DTO.PenaltyLogDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using iText.Commons.Actions.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Repositories
{
    public class PenaltyLogRepository : IPenaltyLogRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<PenaltyLogRepository> _logger;
        private readonly IGenericUserClientRepository _userClient;

        public PenaltyLogRepository(ApplicationDbContext context, ILogger<PenaltyLogRepository> logger, IGenericUserClientRepository userClient)
        {
            _context = context;
            _logger = logger;
            _userClient = userClient;
        }

        private async Task<(decimal absentRate, decimal? anomalyRate)> GetEffectiveRatesAsync(int schoolId, CancellationToken ct = default)
        {
            var rule = await _context.AttendanceRules
                .AsNoTracking()
                .Where(r => r.SchoolId == schoolId)
                .OrderByDescending(r => r.Id) // swap for UpdatedAt desc if available
                .FirstOrDefaultAsync(ct);

            var absentRate = rule?.AbsentDeductionPerAbsent ?? 0m;          // admin-set; fallback to 1 if no rule exists
            decimal? anomalyRate = (rule?.EnableAnomalyTracking ?? false)
                ? rule?.AnomalyDeductionPerAnomaly
                : null;                                                     // null when tracking disabled or no rule

            return (absentRate, anomalyRate);
        }

        // Returns the Absent deduction rate for a specific user based on their assigned AttendanceRule,
        // effective as-of the provided date (fallback to school's latest rule if no assignment is found).
        private async Task<decimal?> GetAbsentRateForUserAsync(Guid userId, int schoolId, DateTime asOf, CancellationToken ct = default)
        {
            // 1) Try user assignment first (effective on/before asOf)
            var asg = await _context.Set<AssignAttendanceRule>()
                .AsNoTracking()
                .Include(a => a.AttendanceRule)
                .Where(a => a.UserId == userId
                            && a.SchoolId == schoolId
                            && (a.EffectiveDate == null || a.EffectiveDate <= asOf)
                            && a.AttendanceRuleId != null)
                .OrderByDescending(a => a.EffectiveDate ?? DateTime.MinValue)
                .ThenByDescending(a => a.Id)
                .FirstOrDefaultAsync(ct);

            if (asg?.AttendanceRule?.AbsentDeductionPerAbsent != null)
                return asg.AttendanceRule.AbsentDeductionPerAbsent;

            // 2) Fallback to the school's latest rule (keeps prior behavior)
            var (absentRate, _) = await GetEffectiveRatesAsync(schoolId, ct);
            return absentRate;
        }



        public async Task<Result<IEnumerable<PenaltyLogResponseDto>>> GetBySchoolIdAsync(int schoolId)
        {
            _logger.LogInformation("Retrieving penalty logs for school {SchoolId} with user information", schoolId);

            try
            {
                // 0) Pull current rates (responsive to AttendanceRule)
                var (absentRate, anomalyRate) = await GetEffectiveRatesAsync(schoolId);

                // 1) Get all users for this school
                var userResult = await _userClient.GetAsync<Result<List<UserResponse>>>($"{ApiConstants.GetAllUsers}/{schoolId}");
                var schoolUsers = userResult?.Data ?? new List<UserResponse>();

                var schoolUserIds = schoolUsers
                    .Where(u => u.Id.HasValue)
                    .Select(u => u.Id!.Value)
                    .ToHashSet();

                if (!schoolUserIds.Any())
                {
                    _logger.LogInformation("No users found for school {SchoolId}", schoolId);
                    return new Result<IEnumerable<PenaltyLogResponseDto>>
                    {
                        Success = true,
                        Data = Enumerable.Empty<PenaltyLogResponseDto>(),
                        Message = "No users found for this school.",
                        StatusCode = "200"
                    };
                }

                // 2) Get penalty logs only for users in this school (latest first)
                var logs = await _context.PenaltyLogs
                    .Include(p => p.PunchData)
                    .Where(p => p.UserId.HasValue && schoolUserIds.Contains(p.UserId.Value))
                    .OrderByDescending(p => p.CreatedAt)
                    .AsNoTracking()
                    .ToListAsync();

                _logger.LogDebug("Retrieved {Count} penalty logs for school {SchoolId}", logs.Count, schoolId);

                // 3) Create user lookup dictionary
                var userLookup = schoolUsers
                    .Where(u => u.Id.HasValue)
                    .ToDictionary(
                        u => u.Id!.Value,
                        u => new
                        {
                            u.FirstName,
                            u.MiddleName,
                            u.LastName,
                            EmployeeId = u.employeeId
                        });

                // 4) Map → Response (dynamic counts + lop impact)
                var result = new List<PenaltyLogResponseDto>();

                foreach (var p in logs)
                {
                    var userId = p.UserId ?? Guid.Empty;

                    // Source flags (unchanged)
                    bool rawApproved = p.PunchData?.IsApproved ?? false;
                    bool rawReverted = p.PunchData?.IsPenaltyReverted ?? false;
                    bool rawRejected = p.PunchData?.IsRejected ?? false;

                    bool respApproved = rawRejected ? false : (rawApproved || rawReverted);
                    bool respReverted = rawRejected ? false : (rawApproved || rawReverted);

                    // Detect absent/anomaly (unchanged)
                    int absentCount =
                        (!string.IsNullOrWhiteSpace(p.PenaltyType) &&
                         p.PenaltyType.Contains("absent", StringComparison.OrdinalIgnoreCase))
                            ? 1
                            : 0;

                    int anomalyCount =
                        (!string.IsNullOrWhiteSpace(p.AnomalyType) &&
                         p.AnomalyType.Contains("anomaly", StringComparison.OrdinalIgnoreCase))
                            ? 1
                            : 0;

                    // 🔹 Deduction from the user's assigned rule (as-of the log time)
                    decimal? perLogDeduction = null;

                    if (absentCount == 1 && userId != Guid.Empty)
                    {
                        // Use the penalty log's own timestamp as "as of" date
                        var asOf = p.CreatedAt;
                        var userAbsentRate = await GetAbsentRateForUserAsync(userId, schoolId, asOf);
                        perLogDeduction = userAbsentRate; // AbsentDeductionPerAbsent
                    }
                    else if (anomalyCount == 1)
                    {
                        // Use the school-level anomaly rate pulled earlier
                        perLogDeduction = anomalyRate; // may be null if disabled
                    }

                    userLookup.TryGetValue(userId, out var info);

                    result.Add(new PenaltyLogResponseDto
                    {
                        Id = p.Id,
                        UserId = p.UserId,
                        FirstName = info?.FirstName,
                        MiddleName = info?.MiddleName,
                        LastName = info?.LastName,
                        EmployeeId = info?.EmployeeId,
                        PunchId = p.PunchId,
                        AnomalyType = p.AnomalyType ?? null,
                        PenaltyType = p.PenaltyType ?? null,
                        LeaveType = p.LeaveType ?? null,
                        // ⭐ set deduction string if we computed it; else keep null
                        Deduction = perLogDeduction.HasValue
                            ? perLogDeduction.Value.ToString(CultureInfo.InvariantCulture)
                            : null,
                        Month = p.Month,
                        IsPenaltyReverted = respReverted,
                        IsApproved = respApproved,
                        IsRejected = rawRejected,
                        IsApplied = p.PunchData?.IsApplied,
                        CreatedAt = p.CreatedAt,
                        UpdatedAt = p.UpdatedAt
                    });
                }

                _logger.LogInformation(
                    "Successfully retrieved {Count} penalty logs for school {SchoolId} with user information",
                    result.Count, schoolId);

                return new Result<IEnumerable<PenaltyLogResponseDto>>
                {
                    Success = true,
                    Data = result,
                    Message = "Penalty logs retrieved successfully (deductions reflect the user's assigned AttendanceRule).",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving penalty logs for school {SchoolId}", schoolId);
                return new Result<IEnumerable<PenaltyLogResponseDto>>
                {
                    Success = false,
                    Data = Enumerable.Empty<PenaltyLogResponseDto>(),
                    Message = "An error occurred while retrieving penalty logs.",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        public async Task<PenaltyLog?> GetByIdAsync(int id)
        {
            _logger.LogInformation("Retrieving penalty log with ID {PenaltyLogId}", id);

            try
            {
                var penaltyLog = await _context.PenaltyLogs
                    .Include(p => p.PunchData)
                    .FirstOrDefaultAsync(x => x.Id == id);

                if (penaltyLog == null)
                {
                    _logger.LogWarning("Penalty log with ID {PenaltyLogId} not found", id);
                    return null;
                }

                _logger.LogInformation("Successfully retrieved penalty log with ID {PenaltyLogId} for user {UserId}", 
                    id, penaltyLog.UserId);
                return penaltyLog;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving penalty log with ID {PenaltyLogId}", id);
                throw;
            }
        }

        public async Task<IEnumerable<PenaltyLog>> GetByUserAsync(Guid id)
        {
            _logger.LogInformation("Retrieving penalty logs for user {UserId}", id);

            try
            {
                var penaltyLogs = await _context.PenaltyLogs
                    .Include(p => p.PunchData)
                    .Where(x => x.UserId == id)
                    .ToListAsync();

                if (!penaltyLogs.Any())
                {
                    _logger.LogWarning("No penalty logs found for user {UserId}", id);
                }
                else
                {
                    _logger.LogInformation("Retrieved {Count} penalty logs for user {UserId}", penaltyLogs.Count, id);
                }

                return penaltyLogs;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving penalty logs for user {UserId}", id);
                throw;
            }
        }



    public async Task<IEnumerable<PenaltyLogResponseDto>> GetByUserWithDetailsAsync(Guid userId, int? schoolId = null)
    {
        _logger.LogInformation("Retrieving penalty logs for user {UserId} with user details", userId);

        try
        {
            var penaltyLogs = await _context.PenaltyLogs
                .Include(p => p.PunchData)
                .Where(x => x.UserId == userId)
                .OrderByDescending(x => x.CreatedAt)
                .AsNoTracking()
                .ToListAsync();

            if (!penaltyLogs.Any())
            {
                _logger.LogWarning("No penalty logs found for user {UserId}", userId);
                return Enumerable.Empty<PenaltyLogResponseDto>();
            }

            // Pull current school-level rates (only if school is known; used as fallback)
            decimal? absentRate = null;
            decimal? anomalyRate = null;

            if (schoolId.HasValue && schoolId.Value > 0)
            {
                var (aRate, anRate) = await GetEffectiveRatesAsync(schoolId.Value);
                absentRate = aRate;
                anomalyRate = anRate;
            }

            // Resolve user details (school-aware when possible)
            string? firstName = null;
            string? middleName = null;
            string? lastName = null;
            string? employeeId = null;

            try
            {
                if (schoolId.HasValue && schoolId.Value > 0)
                {
                    var schoolUsersResult = await _userClient.GetAsync<Result<List<UserResponse>>>(
                        $"{ApiConstants.GetAllUsers}/{schoolId.Value}"
                    );

                    if (schoolUsersResult?.Success == true && schoolUsersResult.Data != null)
                    {
                        var u = schoolUsersResult.Data.FirstOrDefault(su => su.Id == userId);
                        if (u != null)
                        {
                            firstName = u.FirstName;
                            middleName = u.MiddleName;
                            lastName = u.LastName;
                            employeeId = u.employeeId;
                            _logger.LogDebug("Successfully fetched user details for {UserId} from school {SchoolId}", userId, schoolId.Value);
                        }
                        else
                        {
                            _logger.LogWarning("User {UserId} not found in school {SchoolId} user list", userId, schoolId.Value);
                        }
                    }
                    else
                    {
                        _logger.LogWarning("Failed to fetch users for school {SchoolId}", schoolId.Value);
                    }
                }
                else
                {
                    var userResult = await _userClient.GetAsync<Result<UserResponse>>(
                        $"{ApiConstants.GetUserDetails}/{userId}"
                    );

                    if (userResult?.Success == true && userResult.Data != null)
                    {
                        firstName = userResult.Data.FirstName;
                        middleName = userResult.Data.MiddleName;
                        lastName = userResult.Data.LastName;
                        employeeId = userResult.Data.employeeId;
                        _logger.LogDebug("Successfully fetched user details for {UserId}", userId);
                    }
                    else
                    {
                        _logger.LogWarning("Failed to fetch user details for {UserId}: Invalid user or API error", userId);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch user details for user {UserId}", userId);
            }

            // Build response (await-friendly)
            var result = new List<PenaltyLogResponseDto>();

            foreach (var p in penaltyLogs)
            {
                // classify
                int absentCount = (!string.IsNullOrWhiteSpace(p.PenaltyType) &&
                                   p.PenaltyType.Contains("absent", StringComparison.OrdinalIgnoreCase)) ? 1 : 0;

                int anomalyCount = (!string.IsNullOrWhiteSpace(p.AnomalyType) &&
                                    p.AnomalyType.Contains("anomaly", StringComparison.OrdinalIgnoreCase)) ? 1 : 0;

                // compute per-log deduction:
                // - for Absent: prefer user's assigned rule as-of p.CreatedAt, fallback to school rate
                // - for Anomaly: keep using school-level anomaly rate already loaded
                decimal? perLogDeduction = null;

                if (absentCount == 1)
                {
                    if (schoolId.HasValue && schoolId.Value > 0)
                    {
                        // Get per-user rate as-of the log timestamp; fallback to school-level rate
                        var asOf = p.CreatedAt;
                        var userAbsentRate = await GetAbsentRateForUserAsync(userId, schoolId.Value, asOf);
                        perLogDeduction = userAbsentRate ?? absentRate;
                    }
                    else
                    {
                        // no schoolId provided: best we can do is school-level/fallback if available
                        perLogDeduction = absentRate;
                    }
                }
                else if (anomalyCount == 1)
                {
                    perLogDeduction = anomalyRate;
                }

                result.Add(new PenaltyLogResponseDto
                {
                    Id = p.Id,
                    UserId = p.UserId,
                    FirstName = firstName,
                    MiddleName = middleName,
                    LastName = lastName,
                    EmployeeId = employeeId,
                    PunchId = p.PunchId,
                    AnomalyType = p.AnomalyType,
                    PenaltyType = p.PenaltyType,
                    IsPenaltyReverted = p.PunchData != null && p.PunchData.IsPenaltyReverted,
                    IsApproved = p.PunchData != null && p.PunchData.IsApproved,
                    IsRejected = p.PunchData != null && p.PunchData.IsRejected,
                    LeaveType = p.LeaveType,

                    // Prefer rule-based deduction; if still null, keep stored value
                    Deduction = perLogDeduction.HasValue
                        ? perLogDeduction.Value.ToString(CultureInfo.InvariantCulture)
                        : p.Deduction,

                    Month = p.Month,
                    CreatedAt = p.CreatedAt,
                    UpdatedAt = p.UpdatedAt,
                    IsApplied = p.PunchData?.IsApplied
                });
            }

            _logger.LogInformation(
                "Retrieved {Count} penalty logs for user {UserId} with name '{FirstName} {MiddleName} {LastName}' and employee ID '{EmployeeId}'",
                result.Count, userId, firstName, middleName, lastName, employeeId);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving penalty logs for user {UserId}", userId);
            throw;
        }
    }



    public async Task<PenaltyLog> AddAsync(PenaltyLog penaltyLog)
        {
            _logger.LogInformation("Creating penalty log for user {UserId} with penalty type {PenaltyType} and anomaly type {AnomalyType}", 
                penaltyLog.UserId, penaltyLog.PenaltyType, penaltyLog.AnomalyType);

            try
            {
                _context.PenaltyLogs.Add(penaltyLog);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully created penalty log with ID {PenaltyLogId} for user {UserId}. Deduction: {Deduction}, Month: {Month}", 
                    penaltyLog.Id, penaltyLog.UserId, penaltyLog.Deduction, penaltyLog.Month);

                return penaltyLog;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating penalty log for user {UserId}", penaltyLog.UserId);
                throw;
            }
        }

        public async Task<PenaltyLog?> UpdateAsync(int id, PenaltyLog penaltyLog)
        {
            _logger.LogInformation("Updating penalty log with ID {PenaltyLogId}", id);

            try
            {
                var existing = await _context.PenaltyLogs.FindAsync(id);
                if (existing == null)
                {
                    _logger.LogWarning("Penalty log with ID {PenaltyLogId} not found for update", id);
                    return null;
                }

                _logger.LogDebug("Updating penalty log {PenaltyLogId}: AnomalyType={OldAnomalyType}->{NewAnomalyType}, PenaltyType={OldPenaltyType}->{NewPenaltyType}, Deduction={OldDeduction}->{NewDeduction}", 
                    id, existing.AnomalyType, penaltyLog.AnomalyType, existing.PenaltyType, penaltyLog.PenaltyType, existing.Deduction, penaltyLog.Deduction);

                existing.AnomalyType = penaltyLog.AnomalyType;
                existing.PenaltyType = penaltyLog.PenaltyType;
                existing.LeaveType = penaltyLog.LeaveType;
                existing.Deduction = penaltyLog.Deduction;
                existing.Month = penaltyLog.Month;
                existing.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully updated penalty log with ID {PenaltyLogId} for user {UserId}", 
                    id, existing.UserId);

                return existing;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating penalty log with ID {PenaltyLogId}", id);
                throw;
            }
        }

        public async Task<bool> DeleteAsync(int id)
        {
            _logger.LogInformation("Deleting penalty log with ID {PenaltyLogId}", id);

            try
            {
                var penaltyLog = await _context.PenaltyLogs.FindAsync(id);
                if (penaltyLog == null)
                {
                    _logger.LogWarning("Penalty log with ID {PenaltyLogId} not found for deletion", id);
                    return false;
                }

                _logger.LogDebug("Deleting penalty log {PenaltyLogId} for user {UserId} with penalty type {PenaltyType}", 
                    id, penaltyLog.UserId, penaltyLog.PenaltyType);

                _context.PenaltyLogs.Remove(penaltyLog);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully deleted penalty log with ID {PenaltyLogId} for user {UserId}", 
                    id, penaltyLog.UserId);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting penalty log with ID {PenaltyLogId}", id);
                throw;
            }
        }

        private async Task<Dictionary<Guid, (string? FirstName, string? MiddleName, string? LastName, string? EmployeeId)>> GetUserDetailsBatch(List<Guid> userIds)
        {
            _logger.LogDebug("Fetching user details for {UserCount} users", userIds.Count);

            var userDetails = new Dictionary<Guid, (string? FirstName, string? MiddleName, string? LastName, string? EmployeeId)>();

            try
            {
                foreach (var userId in userIds)
                {
                    try
                    {
                        var userResult = await _userClient.GetAsync<Result<UserResponse>>(
                            $"{ApiConstants.GetUserDetails}/{userId}"
                        );

                        if (userResult?.Success == true && userResult.Data != null && userResult.Data.Id.HasValue)
                        {
                            userDetails[userId] = (
                                userResult.Data.FirstName,
                                userResult.Data.MiddleName,
                                userResult.Data.LastName,
                                userResult.Data.employeeId
                            );
                            _logger.LogDebug("Successfully fetched details for user {UserId}: {FirstName} {MiddleName} {LastName} (Employee ID: {EmployeeId})", 
                                userId, userDetails[userId].FirstName, userDetails[userId].MiddleName, userDetails[userId].LastName, userDetails[userId].EmployeeId);
                        }
                        else
                        {
                            _logger.LogWarning("Failed to fetch user details for {UserId}: API call unsuccessful", userId);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error fetching details for user {UserId}, continuing with other users", userId);
                        // Continue with other users if one fails
                    }
                }

                _logger.LogDebug("Successfully fetched details for {SuccessfulCount} out of {RequestedCount} users", 
                    userDetails.Count, userIds.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during batch user details fetch");
                // Return what we have if batch fetch fails
            }

            return userDetails;
        }
    }
}
