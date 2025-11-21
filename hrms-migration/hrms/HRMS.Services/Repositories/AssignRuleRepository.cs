using HRMS.Entity.DTO.AssignRule;
using HRMS.Entity.DTO.AssignRuleDTO;
using HRMS.Entity.DTO.AttendanceRuleDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Linq;
using HRMS.Entity.Common.Enum;

namespace HRMS.Services.Repositories
{
    public class AssignRuleRepository : IAssignRuleRepository
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<AssignRuleRepository> _logger;
        private readonly IGenericUserClientRepository _userClient;

        public AssignRuleRepository(ApplicationDbContext db, ILogger<AssignRuleRepository> logger, IGenericUserClientRepository userClient)
        {
            _db = db;
            _logger = logger;
            _userClient = userClient;
        }

        private async Task<(bool Ok, string Message)> ValidateSmsUserAsync(Guid userId, int schoolId)
        {
            if (userId == Guid.Empty) return (false, "userId is required.");
            if (schoolId <= 0) return (false, "schoolId is required.");

            try
            {
                var res = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                if (res?.Success != true || res.Data is null)
                    return (false, "Target user not found in SMS.");

                if (res.Data.SchoolId != schoolId)
                    return (false, "User is not part of this school.");

                return (true, "OK");
            }
            catch (Exception)
            {
                return (false, "Failed to validate user with SMS.");
            }
        }

        private async Task<(bool Ok, string Message)> AssertHrmsAdminAsync(Guid adminId, int schoolId, CancellationToken ct)
        {
            if (adminId == Guid.Empty) return (false, "adminId is required.");
            if (schoolId <= 0) return (false, "schoolId is required.");

            try
            {
                var res = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{adminId}");
                if (res?.Success != true || res.Data is null)
                    return (false, "Admin user not found in SMS.");

                if (res.Data.SchoolId != schoolId)
                    return (false, "Admin is not part of this school.");

                var allowedRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "hrms_admin",
            "super_admin",
            "it_head"
        };

                var hasAccess = res.Data.Roles?.Any(r => allowedRoles.Contains(r)) ?? false;
                if (!hasAccess)
                    return (false, "Only hrms_admin, super_admin or it_head can manage assign rules.");

                return (true, "OK");
            }
            catch (Exception)
            {
                return (false, "Failed to validate admin with SMS.");
            }
        }

        public async Task<Result<List<GetAllUsersWithAssignedRulesResponse>>> GetAllUsersWithAssignedRulesAsync(
    int schoolId, CancellationToken cancellationToken)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                // DB: AssignRules ⨉ CompanyRules (name)
                var assignRulesQuery =
                    from ar in _db.Set<AssignRule>().AsNoTracking()
                    join cr in _db.Set<CompanyRules>().AsNoTracking() on ar.RuleId equals cr.Id
                    where ar.UserId.HasValue
                    select new
                    {
                        ar.Id,
                        ar.UserId,
                        ar.RuleId,
                        RuleName = cr.LeaveName
                    };

                // Run in parallel
                var dbTask = assignRulesQuery.ToListAsync(cancellationToken);
                var userLookupTask = FetchUserDetailsOptimizedAsync(schoolId); // Dictionary<Guid, UserResponse>

                await Task.WhenAll(dbTask, userLookupTask);

                var assignRules = dbTask.Result;
                var userLookup = userLookupTask.Result;

                if (userLookup.Count == 0)
                    return CreateSuccessResult(new List<GetAllUsersWithAssignedRulesResponse>(), "No users found for this school");

                // ===== Active-only filtering (unchanged logic, just scoping) =====
                var schoolUserIds = new HashSet<Guid>(userLookup.Keys);

                var activeUserIds = userLookup
                    .Where(kv => kv.Value != null && kv.Value.Status == UserStatus.Active)
                    .Select(kv => kv.Key)
                    .ToHashSet();

                // Only ACTIVE users within the school
                var activeSchoolUserIds = new HashSet<Guid>(schoolUserIds);
                activeSchoolUserIds.IntersectWith(activeUserIds);

                var userRulesMap = assignRules
                    .Where(r => r.UserId.HasValue && activeSchoolUserIds.Contains(r.UserId.Value))
                    .GroupBy(r => r.UserId!.Value)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Where(r => !string.IsNullOrWhiteSpace(r.RuleName))
                              .GroupBy(r => r.RuleId)
                              .Select(rg => new LeaveRulesDto
                              {
                                  RuleId = rg.Key,
                                  RuleName = rg.First().RuleName!
                              })
                              .ToList()
                    );

                // Build rows for ACTIVE users who HAVE rules (unchanged)
                var result = userRulesMap.Select(kvp =>
                {
                    var userId = kvp.Key;
                    var rules = kvp.Value;
                    var userDetail = userLookup[userId];
                    var firstRule = assignRules.First(r => r.UserId == userId);

                    return new GetAllUsersWithAssignedRulesResponse
                    {
                        Id = firstRule.Id,
                        UserId = userId,
                        EmployeeId = userDetail.employeeId,
                        FirstName = userDetail.FirstName ?? "Unknown",
                        MiddleName = userDetail.MiddleName,
                        LastName = userDetail.LastName,
                        Department = userDetail.DepartmentName,
                        Designation = userDetail.DesignationName,
                        Rules = rules
                    };
                }).ToList();

                // >>> ONLY change: take users-without-rules from ACTIVE set
                var usersWithoutRules = activeSchoolUserIds.Except(userRulesMap.Keys); // <-- changed

                foreach (var uid in usersWithoutRules)
                {
                    var u = userLookup[uid];
                    result.Add(new GetAllUsersWithAssignedRulesResponse
                    {
                        Id = 0,
                        UserId = uid,
                        EmployeeId = u.employeeId,
                        FirstName = u.FirstName ?? "Unknown",
                        MiddleName = u.MiddleName,
                        LastName = u.LastName,
                        Department = u.DepartmentName,
                        Designation = u.DesignationName,
                        Rules = new List<LeaveRulesDto>() // empty list
                    });
                }

                stopwatch.Stop();
                _logger.LogInformation(
                    "GetAllUsersWithAssignedRulesAsync completed in {ElapsedMs}ms. SchoolId: {SchoolId}, Returned {ResultCount} users",
                    stopwatch.ElapsedMilliseconds, schoolId, result.Count);

                return CreateSuccessResult(result, "Users with assigned rules retrieved successfully");
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex, "Error retrieving users with assigned rules for SchoolId: {SchoolId} after {ElapsedMs}ms",
                    schoolId, stopwatch.ElapsedMilliseconds);
                return CreateErrorResult<List<GetAllUsersWithAssignedRulesResponse>>(
                    "Failed to retrieve users with assigned rules", ex.Message);
            }
        }



        public async Task<Result<AssignRuleDto?>> GetAsync(int id, CancellationToken ct = default)
        {
            using var activity = _logger.BeginScope("GetAssignRule {Id}", id);
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            _logger.LogDebug("Retrieving assign rule with Id: {Id}", id);

            try
            {
                var row = await (from ar in _db.Set<AssignRule>().AsNoTracking()
                                 join cr in _db.Set<CompanyRules>() on ar.RuleId equals cr.Id into ruleJoin
                                 from cr in ruleJoin.DefaultIfEmpty()
                                 where ar.Id == id
                                 select new
                                 {
                                     ar.Id,
                                     ar.AdminId,
                                     ar.UserId,
                                     ar.EffectiveDate,
                                     RuleId = ar.RuleId,
                                     RuleName = cr != null ? cr.LeaveName : null
                                 }).FirstOrDefaultAsync(ct);

                stopwatch.Stop();
                var found = row is not null;

                if (found)
                {
                    _logger.LogDebug("Assign rule found for Id: {Id}, UserId: {UserId}, RuleId: {RuleId} in {ElapsedMs}ms",
                        id, row!.UserId, row.RuleId, stopwatch.ElapsedMilliseconds);
                }
                else
                {
                    _logger.LogInformation("Assign rule not found for Id: {Id} in {ElapsedMs}ms",
                        id, stopwatch.ElapsedMilliseconds);
                }

                var data = row is null ? null : new AssignRuleDto
                {
                    Id = row.Id,
                    AdminId = row.AdminId,
                    UserId = row.UserId,
                    EffectiveDate = row.EffectiveDate,
                    Rules = row.RuleName != null ? new List<LeaveRulesDto>
                    {
                        new LeaveRulesDto { RuleId = row.RuleId, RuleName = row.RuleName }
                    } : new List<LeaveRulesDto>()
                };

                var message = data is null ? "Assign rule not found" : "Assign rule retrieved successfully";
                var statusCode = data is null ? "404" : "200";

                return new Result<AssignRuleDto?>
                {
                    Success = true,
                    Data = data,
                    Message = message,
                    StatusCode = statusCode,
                    Errors = null
                };
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("GetAsync operation was cancelled for Id: {Id}", id);
                throw;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex, "Error retrieving assign rule with Id: {Id} after {ElapsedMs}ms",
                    id, stopwatch.ElapsedMilliseconds);
                return CreateErrorResult<AssignRuleDto?>("Failed to retrieve assign rule", ex.Message);
            }
        }

        public async Task<Result<List<int>>> CreateAsync(CreateAssignRuleDto dto, CancellationToken ct = default)
        {
            try
            {
                // basic validations
                if (dto.SchoolId <= 0)
                    return CreateValidationErrorResult<List<int>>("schoolId is required.", "schoolId is required.");
                if (dto.RuleIds is null || dto.RuleIds.Count == 0)
                    return CreateValidationErrorResult<List<int>>("At least one rule ID must be provided", "At least one rule ID must be provided");

                // SMS validations
                var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId, ct);
                if (!adminCheck.Ok)
                    return CreateValidationErrorResult<List<int>>(adminCheck.Message, adminCheck.Message);

                var userCheck = await ValidateSmsUserAsync(dto.UserId, dto.SchoolId);
                if (!userCheck.Ok)
                    return CreateValidationErrorResult<List<int>>(userCheck.Message, userCheck.Message);

                var distinctRules = dto.RuleIds.Distinct().ToList();
                _logger.LogDebug("Validating {RuleCount} rule IDs exist", distinctRules.Count);
                await EnsureRulesExistAsync(distinctRules, ct);
                _logger.LogDebug("Rule validation completed successfully");

                // Prefetch existing assignments for (user, rules, school)
                var existingRuleIds = await _db.Set<AssignRule>()
                    .AsNoTracking()
                    .Where(ar => ar.SchoolId == dto.SchoolId
                                 && ar.UserId == dto.UserId
                                 && distinctRules.Contains(ar.RuleId))
                    .Select(ar => ar.RuleId)
                    .ToListAsync(ct);

                var existingSet = existingRuleIds.ToHashSet();
                var duplicates = new List<int>();       // which ruleIds are already assigned
                var createdIds = new List<int>();

                _logger.LogInformation(
                    "Starting transaction to create up to {RuleCount} assign rules for UserId: {UserId}, AdminId: {AdminId}, SchoolId: {SchoolId}",
                    distinctRules.Count, dto.UserId, dto.AdminId, dto.SchoolId);

                var sw = System.Diagnostics.Stopwatch.StartNew();
                using var tx = await _db.Database.BeginTransactionAsync(ct);
                try
                {
                    foreach (var ruleId in distinctRules)
                    {
                        if (existingSet.Contains(ruleId))
                        {
                            duplicates.Add(ruleId);
                            _logger.LogDebug("Skipping existing assignment for User, RuleId {RuleId}", dto.UserId, ruleId);
                            continue;
                        }

                        var entity = new AssignRule
                        {
                            AdminId = dto.AdminId,
                            UserId = dto.UserId,
                            EffectiveDate = dto.EffectiveDate,
                            RuleId = ruleId,
                            SchoolId = dto.SchoolId
                        };

                        _db.Set<AssignRule>().Add(entity);
                        await _db.SaveChangesAsync(ct);
                        createdIds.Add(entity.Id);

                        _logger.LogDebug("Created assign rule with Id: {AssignRuleId} for RuleId: {RuleId}", entity.Id, ruleId);
                    }

                    await tx.CommitAsync(ct);
                    sw.Stop();

                    // Build responses
                    if (createdIds.Count == 0 && duplicates.Count > 0)
                    {
                        var msg = $"User already has RuleIds: {string.Join(", ", duplicates.Distinct())}.";
                        _logger.LogInformation("No new assignments created; all requested ruleIds were duplicates. {Message}", msg);

                        // 400 – all duplicates
                        return CreateValidationErrorResult<List<int>>(
                            "Some or all assignments already exist.",
                            msg
                        );
                    }

                    if (duplicates.Count > 0)
                    {
                        // 207 – partial success
                        var msg = $"Assign rules created successfully: {createdIds.Count}. " +
                                  $"However, some assignments were skipped because they already exist. " +
                                  $"User already has RuleIds: {string.Join(", ", duplicates.Distinct())}.";

                        var result = CreateSuccessResult(createdIds, msg, "207");
                        result.Errors = duplicates
                            .Distinct()
                            .Select(rid => new Errors { ErrorMessage = $"User {dto.UserId} already has Rule {rid} assigned." })
                            .ToList();

                        _logger.LogInformation(
                            "Assign rules partial success in {ElapsedMs}ms. Created={Created}, Skipped(Duplicates)={Skipped}. AssignRuleIds: [{AssignRuleIds}]",
                            sw.ElapsedMilliseconds, createdIds.Count, duplicates.Count, string.Join(", ", createdIds));

                        return result;
                    }

                    // 201 – clean success
                    _logger.LogInformation(
                        "Transaction completed successfully in {ElapsedMs}ms. Created {Count} assign rules for UserId: {UserId}. AssignRuleIds: [{AssignRuleIds}]",
                        sw.ElapsedMilliseconds, createdIds.Count, dto.UserId, string.Join(", ", createdIds));

                    return CreateSuccessResult(createdIds, $"Assign rules created successfully ({createdIds.Count} rules)", "201");
                }
                catch
                {
                    sw.Stop();
                    _logger.LogWarning("Transaction rolled back after {ElapsedMs}ms due to error during assign rule creation",
                        sw.ElapsedMilliseconds);
                    await tx.RollbackAsync(ct);
                    throw;
                }
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Validation error creating assign rule for UserId: {UserId}. Error: {Message}", dto.UserId, ex.Message);
                return CreateValidationErrorResult<List<int>>(ex.Message, ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating assign rule");
                return CreateErrorResult<List<int>>("Failed to create assign rule", ex.Message);
            }
        }




        public async Task<Result<List<int>>> CreateBulkAsync(CreateAssignRuleBulkDto dto, CancellationToken ct = default)
        {
            try
            {
                if (dto.SchoolId <= 0)
                    return CreateValidationErrorResult<List<int>>("schoolId is required.", "schoolId is required.");
                if (dto.UserIds is null || dto.UserIds.Count == 0)
                    return CreateValidationErrorResult<List<int>>("At least one user must be selected.", "At least one user must be selected.");
                if (dto.RuleIds is null || dto.RuleIds.Count == 0)
                    return CreateValidationErrorResult<List<int>>("At least one rule ID must be provided", "At least one rule ID must be provided");

                var distinctRuleIds = dto.RuleIds.Distinct().ToList();

                // Validate admin & users
                var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId, ct);
                if (!adminCheck.Ok)
                    return CreateValidationErrorResult<List<int>>(adminCheck.Message, adminCheck.Message);

                foreach (var uid in dto.UserIds.Distinct())
                {
                    var userCheck = await ValidateSmsUserAsync(uid, dto.SchoolId);
                    if (!userCheck.Ok)
                        return CreateValidationErrorResult<List<int>>(userCheck.Message, userCheck.Message);
                }

                // Ensure *all* requested rules exist
                await EnsureRulesExistAsync(distinctRuleIds, ct);

                var createdIds = new List<int>();
                var duplicates = new List<(Guid UserId, int RuleId)>(); // collect already-assigned pairs

                using var tx = await _db.Database.BeginTransactionAsync(ct);
                try
                {
                    var userIds = dto.UserIds.Distinct().ToList();

                    // Prefetch existing (user,rule) to avoid duplicates
                    var existing = await _db.Set<AssignRule>()
                        .AsNoTracking()
                        .Where(ar => ar.SchoolId == dto.SchoolId
                                     && ar.UserId.HasValue
                                     && userIds.Contains(ar.UserId.Value)
                                     && distinctRuleIds.Contains(ar.RuleId))
                        .Select(ar => new { ar.UserId, ar.RuleId })
                        .ToListAsync(ct);

                    var existingSet = new HashSet<(Guid, int)>(
                        existing.Where(e => e.UserId.HasValue).Select(e => (e.UserId!.Value, e.RuleId)));

                    foreach (var uid in userIds)
                    {
                        foreach (var ruleId in distinctRuleIds)
                        {
                            if (existingSet.Contains((uid, ruleId)))
                            {
                                // record duplicate for messaging
                                duplicates.Add((uid, ruleId));
                                _logger.LogDebug("Skipping existing assignment for User: {UserId}, RuleId: {RuleId}", uid, ruleId);
                                continue;
                            }

                            var entity = new AssignRule
                            {
                                AdminId = dto.AdminId,
                                UserId = uid,
                                EffectiveDate = dto.EffectiveDate,
                                RuleId = ruleId,
                                SchoolId = dto.SchoolId
                            };

                            _db.Set<AssignRule>().Add(entity);
                            await _db.SaveChangesAsync(ct);
                            createdIds.Add(entity.Id);
                        }
                    }

                    await tx.CommitAsync(ct);

                    // Build the appropriate response
                    if (createdIds.Count == 0 && duplicates.Count > 0)
                    {
                        // All requested pairs were already assigned
                        var msg = BuildDuplicateMessage(duplicates);
                        _logger.LogInformation("Bulk assign rules: no new assignments; all were duplicates. {Message}", msg);
                        return CreateValidationErrorResult<List<int>>(
                            "Some or all assignments already exist.",
                            msg);
                    }

                    if (duplicates.Count > 0)
                    {
                        // Partial success – created some, skipped some
                        var msg = $"Assign rules created successfully: {createdIds.Count}. " +
                                  $"However, some assignments were skipped because they already exist. " +
                                  BuildDuplicateMessage(duplicates);

                        var result = CreateSuccessResult(createdIds, msg, "207"); // 207 Multi-Status (semantic)
                                                                                  // also surface per-duplicate entries in Errors for UI display
                        result.Errors = duplicates
                            .Select(d => new Errors { ErrorMessage = $"User {d.UserId} already has Rule {d.RuleId} assigned." })
                            .ToList();

                        _logger.LogInformation("Bulk assign rules partial success: created={Created} skipped={Skipped}",
                            createdIds.Count, duplicates.Count);
                        return result;
                    }

                    // Clean success
                    _logger.LogInformation("Bulk assign rules created: users={UserCount}, rules={RuleCount}, created={Created}",
                        dto.UserIds.Distinct().Count(), distinctRuleIds.Count, createdIds.Count);

                    return CreateSuccessResult(createdIds,
                        $"Assign rules created successfully for {createdIds.Count} assignments", "201");
                }
                catch
                {
                    await tx.RollbackAsync(ct);
                    throw;
                }
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Validation error creating bulk assign rules: {Message}", ex.Message);
                return CreateValidationErrorResult<List<int>>(ex.Message, ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating bulk assign rules");
                return CreateErrorResult<List<int>>("Failed to create bulk assign rules", ex.Message);
            }

            // --- local helper ---
            string BuildDuplicateMessage(IEnumerable<(Guid UserId, int RuleId)> dups)
            {
                // Group by user to make message concise: User X: 3,5; User Y: 2
                var grouped = dups
                    .GroupBy(x => x.UserId)
                    .Select(g => $"User {g.Key}: {string.Join(", ", g.Select(x => x.RuleId).Distinct())}");

                return "Already assigned (user -> ruleIds): " + string.Join(" | ", grouped);
            }
        }




        public async Task<Result<bool>> UpdateAsync(int id, CreateAssignRuleDto dto, CancellationToken ct = default)
        {
            using var activity = _logger.BeginScope("UpdateAssignRule {Id}", id);
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            _logger.LogDebug("Updating assign rule Id: {Id} for UserId: {UserId}, AdminId: {AdminId}, SchoolId: {SchoolId}",
                id, dto.UserId, dto.AdminId, dto.SchoolId);

            try
            {
                if (dto.SchoolId <= 0)
                    return new Result<bool> { Success = false, Data = false, Message = "schoolId is required.", StatusCode = "422" };

                // SMS validations
                var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId, ct);
                if (!adminCheck.Ok)
                    return new Result<bool> { Success = false, Data = false, Message = adminCheck.Message, StatusCode = "403" };

                var userCheck = await ValidateSmsUserAsync(dto.UserId, dto.SchoolId);
                if (!userCheck.Ok)
                    return new Result<bool> { Success = false, Data = false, Message = userCheck.Message, StatusCode = "422" };

                var entity = await _db.Set<AssignRule>()
                                      .FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity is null)
                {
                    stopwatch.Stop();
                    _logger.LogWarning("Assign rule not found for update. Id: {Id}, SearchTime: {ElapsedMs}ms",
                        id, stopwatch.ElapsedMilliseconds);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Assign rule not found",
                        StatusCode = "404"
                    };
                }

                // Track changes
                var originalUserId = entity.UserId;
                var originalRuleId = entity.RuleId;
                var originalAdminId = entity.AdminId;
                var originalEffectiveDate = entity.EffectiveDate;
                var originalSchoolId = entity.SchoolId;

                // If provided, validate & apply new rule
                if (dto.RuleIds is { Count: > 0 })
                {
                    var ruleId = dto.RuleIds.FirstOrDefault();
                    if (ruleId != 0)
                    {
                        _logger.LogDebug("Validating new RuleId: {RuleId}", ruleId);
                        await EnsureRulesExistAsync(new List<int> { ruleId }, ct);
                        entity.RuleId = ruleId;
                    }
                }

                entity.AdminId = dto.AdminId;
                entity.UserId = dto.UserId;
                entity.EffectiveDate = dto.EffectiveDate;
                entity.SchoolId = dto.SchoolId;

                await _db.SaveChangesAsync(ct);
                stopwatch.Stop();

                // Compose change log
                var changes = new List<string>();
                if (originalUserId != dto.UserId) changes.Add($"UserId: {originalUserId} → {dto.UserId}");
                if (originalRuleId != entity.RuleId) changes.Add($"RuleId: {originalRuleId} → {entity.RuleId}");
                if (originalAdminId != dto.AdminId) changes.Add($"AdminId: {originalAdminId} → {dto.AdminId}");
                if (originalEffectiveDate != dto.EffectiveDate) changes.Add($"EffectiveDate: {originalEffectiveDate} → {dto.EffectiveDate}");
                if (originalSchoolId != dto.SchoolId) changes.Add($"SchoolId: {originalSchoolId} → {dto.SchoolId}");

                if (changes.Any())
                {
                    _logger.LogInformation("Assign rule updated successfully. Id: {Id}, Changes: [{Changes}], ElapsedTime: {ElapsedMs}ms",
                        id, string.Join(", ", changes), stopwatch.ElapsedMilliseconds);
                }
                else
                {
                    _logger.LogInformation("Assign rule update completed with no changes. Id: {Id}, ElapsedTime: {ElapsedMs}ms",
                        id, stopwatch.ElapsedMilliseconds);
                }

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Assign rule updated successfully",
                    StatusCode = "200"
                };
            }
            catch (ArgumentException ex)
            {
                stopwatch.Stop();
                _logger.LogWarning(ex, "Validation error updating assign rule {Id} after {ElapsedMs}ms: {Message}",
                    id, stopwatch.ElapsedMilliseconds, ex.Message);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = ex.Message,
                    StatusCode = "400",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("Update operation was cancelled for Id: {Id}", id);
                throw;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex, "Error updating assign rule with Id: {Id} after {ElapsedMs}ms", id, stopwatch.ElapsedMilliseconds);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to update assign rule",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        public async Task<Result<bool>> DeleteAsync(int id, int schoolId, CancellationToken ct = default)
        {
            using var activity = _logger.BeginScope("DeleteAssignRule {Id} (schoolId={SchoolId})", id, schoolId);
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            _logger.LogDebug("Attempting to delete assign rule with Id: {Id}, SchoolId: {SchoolId}", id, schoolId);

            try
            {
                if (schoolId <= 0)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "schoolId is required.",
                        StatusCode = "422",
                        Errors = new List<Errors> { new() { ErrorMessage = "schoolId must be > 0" } }
                    };
                }

                // Load and ensure the record belongs to the specified school
                var entity = await _db.Set<AssignRule>()
                                      .FirstOrDefaultAsync(x => x.Id == id, ct);

                if (entity is null)
                {
                    stopwatch.Stop();
                    _logger.LogWarning("Assign rule not found for deletion. Id: {Id}, SearchTime: {ElapsedMs}ms",
                        id, stopwatch.ElapsedMilliseconds);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Assign rule not found",
                        StatusCode = "404"
                    };
                }

                if (entity.SchoolId != schoolId)
                {
                    stopwatch.Stop();
                    _logger.LogWarning("Assign rule schoolId mismatch. Id: {Id}, EntitySchoolId: {EntitySchoolId}, RequestSchoolId: {SchoolId}",
                        id, entity.SchoolId, schoolId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Mismatched schoolId for this assign rule.",
                        StatusCode = "403"
                    };
                }

                _logger.LogDebug("Found assign rule for deletion. Id: {Id}, UserId: {UserId}, RuleId: {RuleId}, SchoolId: {SchoolId}",
                    id, entity.UserId, entity.RuleId, entity.SchoolId);

                _db.Remove(entity);
                await _db.SaveChangesAsync(ct);
                stopwatch.Stop();

                _logger.LogInformation("Assign rule deleted successfully. Id: {Id}, UserId: {UserId}, SchoolId: {SchoolId}, ElapsedTime: {ElapsedMs}ms",
                    id, entity.UserId, entity.SchoolId, stopwatch.ElapsedMilliseconds);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Assign rule deleted successfully",
                    StatusCode = "200"
                };
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("Delete operation was cancelled for Id: {Id}", id);
                throw;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex, "Error deleting assign rule with Id: {Id} after {ElapsedMs}ms",
                    id, stopwatch.ElapsedMilliseconds);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to delete assign rule",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        public async Task<Result<List<UserWithRulesDto>>> ListUsersForAdminAsync(
    Guid adminId, string? search, int page, int pageSize, CancellationToken ct = default)
        {
            _logger.LogInformation("Users.ListForAdmin: admin={AdminId}, page={Page}, size={Size}, search='{Search}'",
                adminId, page, pageSize, search);

            // Guardrails
            if (page <= 0) page = 1;
            if (pageSize <= 0 || pageSize > 200) pageSize = 50;

            try
            {
                // 1) Get admin from SMS to discover their SchoolId
                var adminRes = await _userClient.GetAsync<Result<UserResponse>>(
                    $"{ApiConstants.GetUserDetails}/{adminId}");
                if (!(adminRes?.Success ?? false) || adminRes!.Data == null || !(adminRes.Data.SchoolId.HasValue))
                {
                    return new Result<List<UserWithRulesDto>>
                    {
                        Success = false,
                        Data = new List<UserWithRulesDto>(),
                        Message = "Admin not found in SMS or SchoolId missing",
                        StatusCode = "404",
                        Errors = new List<Errors> { new() { ErrorMessage = "Missing admin or SchoolId." } }
                    };
                }
                int schoolId = adminRes.Data.SchoolId!.Value;

                // 2) Fetch all SMS users for admin's school
                var usersRes = await _userClient.GetAsync<Result<List<UserResponse>>>(
                    $"{ApiConstants.GetAllUsers}/{schoolId}");
                var allUsers = usersRes?.Data ?? new List<UserResponse>();

                // 3) Filter: (optional) you originally had "AdminId == adminId or Id == adminId".
                //    SMS does not expose AdminId; instead we show all users in the admin's school,
                //    plus the admin themself (already included).
                IEnumerable<UserResponse> filtered = allUsers;

                // Search by EmpId or Name
                if (!string.IsNullOrWhiteSpace(search))
                {
                    var s = search.Trim().ToLowerInvariant();
                    static string FullName(UserResponse u)
                    {
                        var parts = new[] { u.FirstName, u.MiddleName, u.LastName }
                            .Where(x => !string.IsNullOrWhiteSpace(x));
                        return string.Join(" ", parts);
                    }

                    filtered = filtered.Where(u =>
                        (u.employeeId ?? string.Empty).ToLowerInvariant().Contains(s) ||
                        FullName(u).ToLowerInvariant().Contains(s));
                }

                // 4) Pagination
                var paged = filtered
                    .Where(u => u.Id.HasValue)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();

                var pagedIds = paged.Select(u => u.Id!.Value).ToList();
                if (pagedIds.Count == 0)
                {
                    return new Result<List<UserWithRulesDto>>
                    {
                        Success = true,
                        Data = new List<UserWithRulesDto>(),
                        Message = "No users",
                        StatusCode = "200"
                    };
                }

                // 5) Latest assignment per user (by AssignRule.Id) – only for paged users
                var latestAssigns = await _db.Set<AssignRule>()
                    .AsNoTracking()
                    .Where(ar => ar.UserId.HasValue && pagedIds.Contains(ar.UserId.Value))
                    .GroupBy(ar => ar.UserId!.Value)
                    .Select(g => g.OrderByDescending(x => x.Id).First())
                    .ToListAsync(ct);

                var assignByUser = latestAssigns
                    .Where(a => a != null)
                    .ToDictionary(a => a!.UserId, a => a!);

                // Fetch the rules referenced
                var ruleIds = latestAssigns.Where(a => a != null).Select(a => a!.RuleId).Distinct().ToList();
                var ruleMap = await _db.Set<CompanyRules>()
                    .AsNoTracking()
                    .Where(r => ruleIds.Contains(r.Id))
                    .ToDictionaryAsync(r => r.Id, r => r.LeaveName ?? string.Empty, ct);

                // 6) Shape DTOs
                static string ComposeName(UserResponse u)
                {
                    var parts = new[] { u.FirstName, u.MiddleName, u.LastName }
                        .Where(x => !string.IsNullOrWhiteSpace(x));
                    return string.Join(" ", parts);
                }

                var rows = paged.Select(u =>
                {
                    var id = u.Id!.Value;
                    var rules = new List<string>();

                    if (assignByUser.TryGetValue(id, out var ar) && ruleMap.TryGetValue(ar.RuleId, out var ruleName))
                    {
                        rules.Add(ruleName);
                    }

                    return new UserWithRulesDto
                    {
                        Id = id,
                        EmpId = u.employeeId ?? string.Empty,
                        Name = ComposeName(u),
                        RulesApplied = rules
                    };
                }).ToList();

                return new Result<List<UserWithRulesDto>>
                {
                    Success = true,
                    Data = rows,
                    Message = "Users with rules retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving users for admin: {AdminId}", adminId);
                return new Result<List<UserWithRulesDto>>
                {
                    Success = false,
                    Data = new List<UserWithRulesDto>(),
                    Message = "Failed to retrieve users with rules",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }


        public async Task<Result<AssignRuleDto>> GetUserRuleAssignmentsAsync(Guid userId, CancellationToken cancellationToken)
        {
            try
            {
                var assignedRules = await (from ar in _db.Set<AssignRule>().AsNoTracking()
                                           join cr in _db.Set<CompanyRules>() on ar.RuleId equals cr.Id into ruleJoin
                                           from cr in ruleJoin.DefaultIfEmpty()
                                           where ar.UserId == userId
                                           select new
                                           {
                                               AssignRuleId = ar.Id,
                                               ar.AdminId,
                                               ar.UserId,
                                               ar.EffectiveDate,
                                               RuleId = ar.RuleId,
                                               RuleName = cr != null ? cr.LeaveName : null
                                           }).ToListAsync(cancellationToken);

                if (!assignedRules.Any())
                {
                    return new Result<AssignRuleDto>
                    {
                        Success = true,
                        Data = new AssignRuleDto
                        {
                            Id = 0,
                            AdminId = null,
                            UserId = userId,
                            EffectiveDate = null,
                            Rules = new List<LeaveRulesDto>()
                        },
                        Message = "No rules assigned to this user",
                        StatusCode = "200"
                    };
                }

                // Get the most recent assignment for basic info
                var mostRecent = assignedRules.OrderByDescending(x => x.AssignRuleId).First();

                var result = new AssignRuleDto
                {
                    Id = mostRecent.AssignRuleId,
                    AdminId = mostRecent.AdminId,
                    UserId = userId,
                    EffectiveDate = mostRecent.EffectiveDate,
                    Rules = assignedRules
                        .Where(x => !string.IsNullOrEmpty(x.RuleName))
                        .Select(x => new LeaveRulesDto { RuleId = x.RuleId, RuleName = x.RuleName! })
                        .DistinctBy(x => x.RuleId)
                        .ToList()
                };

                _logger.LogInformation("Retrieved {Count} assigned rules for user {UserId}", result.Rules.Count, userId);
                return new Result<AssignRuleDto>
                {
                    Success = true,
                    Data = result,
                    Message = $"User rule assignments retrieved successfully ({result.Rules.Count} rules)",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving rule assignments for user: {UserId}", userId);
                return new Result<AssignRuleDto>
                {
                    Success = false,
                    Message = "Failed to retrieve user rule assignments",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        private async Task EnsureRulesExistAsync(List<int> ruleIds, CancellationToken ct)
        {
            var distinctRuleIds = ruleIds.Distinct().ToList();
            _logger.LogDebug("Validating {RuleCount} distinct rule IDs: [{RuleIds}]",
                distinctRuleIds.Count, string.Join(", ", distinctRuleIds));

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var count = await _db.Set<CompanyRules>()
                                 .CountAsync(r => ruleIds.Contains(r.Id), ct);
            stopwatch.Stop();

            _logger.LogDebug("Rule validation completed in {ElapsedMs}ms. Found {FoundCount}/{ExpectedCount} rules",
                stopwatch.ElapsedMilliseconds, count, distinctRuleIds.Count);

            if (count != distinctRuleIds.Count)
            {
                _logger.LogWarning("Rule validation failed. Expected {ExpectedCount} rules, found {FoundCount}. RuleIds: [{RuleIds}]",
                    distinctRuleIds.Count, count, string.Join(", ", distinctRuleIds));
                throw new ArgumentException("One or more RuleIds do not exist.");
            }
        }

    public async Task<Result<List<UserAttendanceRuleListDto>>> GetAllUsersWithAttendanceRulesAsync(int schoolId, CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            _logger.LogInformation("Fetching all users with attendance rules for SchoolId: {SchoolId}", schoolId);

            // DB: AssignAttendanceRules ⨉ AttendanceRules (name)
            var assignAttendanceRulesQuery =
                from aar in _db.Set<AssignAttendanceRule>().AsNoTracking()
                join ar in _db.Set<AttendanceRule>().AsNoTracking() on aar.AttendanceRuleId equals ar.Id
                where aar.UserId.HasValue
                select new
                {
                    aar.Id,
                    aar.UserId,
                    aar.AttendanceRuleId,
                    RuleName = ar.RuleName,
                    aar.EffectiveDate
                };

            // Run in parallel
            var dbTask = assignAttendanceRulesQuery.ToListAsync(cancellationToken);
            var userLookupTask = FetchUserDetailsOptimizedAsync(schoolId); // Dictionary<Guid, UserResponse>

            await Task.WhenAll(dbTask, userLookupTask);

            var assignAttendanceRules = dbTask.Result;
            var userLookup = userLookupTask.Result;  // Dictionary<Guid, UserResponse>

            // If no users at all, return empty
            if (userLookup.Count == 0)
            {
                _logger.LogInformation("No users found for SchoolId: {SchoolId}", schoolId);
                return CreateSuccessResult(new List<UserAttendanceRuleListDto>(), "No users found for this school");
            }

            // 🔥 FILTER: Only include ACTIVE users
            var activeUserIds = userLookup
                .Where(kv => kv.Value != null && kv.Value.Status == UserStatus.Active)
                .Select(kv => kv.Key)
                .ToHashSet();

            _logger.LogDebug("Filtered {ActiveCount} active users out of {TotalCount} total users for SchoolId: {SchoolId}",
                activeUserIds.Count, userLookup.Count, schoolId);

            // Group attendance rules by user (only for ACTIVE users)
            var userAttendanceRulesMap = assignAttendanceRules
                .Where(r => r.UserId.HasValue && activeUserIds.Contains(r.UserId.Value))
                .GroupBy(r => r.UserId!.Value)
                .ToDictionary(
                    g => g.Key,
                    g => g.Where(r => !string.IsNullOrEmpty(r.RuleName))
                          .GroupBy(r => r.AttendanceRuleId)
                          .Select(rg => new AssignedAttendanceRuleDto
                          {
                              RuleId = (int)rg.Key,
                              RuleName = rg.First().RuleName!,
                              EffectiveDate = rg.First().EffectiveDate
                          })
                          .ToList()
                );

            // Build result list
            var result = new List<UserAttendanceRuleListDto>();

            // Add users with attendance rules (only ACTIVE)
            foreach (var kvp in userAttendanceRulesMap)
            {
                var userId = kvp.Key;
                var rules = kvp.Value;
                var userDetail = userLookup[userId];

                result.Add(new UserAttendanceRuleListDto
                {
                    UserId = userId,
                    EmployeeId = userDetail.employeeId,
                    FirstName = userDetail.FirstName ?? "Unknown",
                    MiddleName = userDetail.MiddleName,
                    LastName = userDetail.LastName,
                    DepartmentId = userDetail.DepartmentId,
                    Department = userDetail.DepartmentName,
                    DesignationId = userDetail.DesignationId,
                    Designation = userDetail.DesignationName,
                    SchoolId = userDetail.SchoolId,
                    Rules = rules
                });
            }

            // Add ACTIVE users without attendance rules
            var usersWithoutRules = activeUserIds.Except(userAttendanceRulesMap.Keys);
            foreach (var uid in usersWithoutRules)
            {
                var u = userLookup[uid];
                result.Add(new UserAttendanceRuleListDto
                {
                    UserId = uid,
                    EmployeeId = u.employeeId,
                    FirstName = u.FirstName ?? "Unknown",
                    MiddleName = u.MiddleName,
                    LastName = u.LastName,
                    DepartmentId = u.DepartmentId,
                    Department = u.DepartmentName,
                    DesignationId = u.DesignationId,
                    Designation = u.DesignationName,
                    SchoolId = u.SchoolId,
                    Rules = null // or new List<AssignedAttendanceRuleDto>() for empty list
                });
            }

            // Optional: Sort by name for stable ordering
            result = result.OrderBy(r => r.FirstName).ThenBy(r => r.LastName).ToList();

            stopwatch.Stop();
            _logger.LogInformation("GetAllUsersWithAttendanceRulesAsync completed in {ElapsedMs}ms. SchoolId: {SchoolId}, Active users: {ActiveCount}, Returned {ResultCount} users",
                stopwatch.ElapsedMilliseconds, schoolId, activeUserIds.Count, result.Count);

            return CreateSuccessResult(result, "Users with attendance rules retrieved successfully");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error retrieving users with attendance rules for SchoolId: {SchoolId} after {ElapsedMs}ms",
                schoolId, stopwatch.ElapsedMilliseconds);
            return CreateErrorResult<List<UserAttendanceRuleListDto>>(
                "Failed to retrieve users with attendance rules", ex.Message);
        }
    }



        private async Task<Dictionary<Guid, UserResponse>> FetchUserDetailsOptimizedAsync(int schoolId)
        {
            if (schoolId == 0)
            {
                return new Dictionary<Guid, UserResponse>();
            }

            var apiUrl = $"{ApiConstants.GetAllUsers}/{schoolId}";

            try
            {
                var usersResult = await _userClient.GetAsync<Result<List<UserResponse>>>(apiUrl);

                if (usersResult?.Success == true && usersResult.Data != null)
                {
                    // Create optimized lookup dictionary filtering by schoolId upfront
                    return usersResult.Data
                        .Where(u => u.Id.HasValue && u.SchoolId == schoolId)
                        .ToDictionary(u => u.Id!.Value);
                }

                return new Dictionary<Guid, UserResponse>();
            }
            catch
            {
                return new Dictionary<Guid, UserResponse>();
            }
        }

        private async Task<Dictionary<Guid, UserResponse>> FetchUserDetailsAsync(
            int? schoolId, HashSet<Guid> userIds)
        {
            using var activity = _logger.BeginScope("FetchUserDetails");

            if (schoolId == 0)
            {
                _logger.LogWarning("No school ID available for fetching user details. Requested {UserCount} users", userIds.Count);
                return new Dictionary<Guid, UserResponse>();
            }

            var apiUrl = $"{ApiConstants.GetAllUsers}/{schoolId}";
            _logger.LogDebug("Fetching user details from external API. URL: {ApiUrl}, SchoolId: {SchoolId}, RequestedUserCount: {UserCount}",
                apiUrl, schoolId, userIds.Count);

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var usersResult = await _userClient.GetAsync<Result<List<UserResponse>>>(apiUrl);
                stopwatch.Stop();

                if (usersResult?.Success == true && usersResult.Data != null)
                {
                    // Create lookup dictionary for O(1) user access
                    var matchedUsers = usersResult.Data
                        .Where(u => u.Id.HasValue && userIds.Contains(u.Id.Value))
                        .ToDictionary(u => u.Id!.Value);

                    _logger.LogInformation("External API call successful in {ElapsedMs}ms. " +
                        "Total users returned: {TotalUsers}, Matched users: {MatchedUsers}/{RequestedUsers}",
                        stopwatch.ElapsedMilliseconds, usersResult.Data.Count, matchedUsers.Count, userIds.Count);

                    if (matchedUsers.Count < userIds.Count && _logger.IsEnabled(LogLevel.Debug))
                    {
                        var unmatchedIds = userIds.Except(matchedUsers.Keys).ToList();
                        _logger.LogDebug("Some users not found in API response. Unmatched UserIds: [{UnmatchedIds}]",
                            string.Join(", ", unmatchedIds));
                    }

                    return matchedUsers;
                }

                _logger.LogWarning("External API returned unsuccessful result in {ElapsedMs}ms. " +
                    "Success: {Success}, HasData: {HasData}, AdminId: {AdminId}",
                    stopwatch.ElapsedMilliseconds, usersResult?.Success, usersResult?.Data != null, schoolId);
                return new Dictionary<Guid, UserResponse>();
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _logger.LogError(ex, "Failed to fetch user details from external API in {ElapsedMs}ms. " +
                    "AdminId: {AdminId}, URL: {ApiUrl}, RequestedUserCount: {UserCount}",
                    stopwatch.ElapsedMilliseconds, schoolId, apiUrl, userIds.Count);
                return new Dictionary<Guid, UserResponse>();
            }
        }

        private static Result<T> CreateSuccessResult<T>(T data, string message)
        {
            return CreateSuccessResult(data, message, "200");
        }

        private static Result<T> CreateSuccessResult<T>(T data, string message, string statusCode)
        {
            return new Result<T>
            {
                Success = true,
                Data = data,
                Message = message,
                StatusCode = statusCode
                // Errors is null by default, so isError will be false
            };
        }

        private static Result<T> CreateErrorResult<T>(string message, string errorMessage)
        {
            return new Result<T>
            {
                Success = false,
                Data = default(T),
                Message = message,
                StatusCode = "500",
                Errors = new List<Errors> { new() { ErrorMessage = errorMessage } }
                // isError will automatically be true due to Errors collection
            };
        }

        private static Result<T> CreateValidationErrorResult<T>(string message, string errorMessage)
        {
            return new Result<T>
            {
                Success = false,
                Data = default(T),
                Message = message,
                StatusCode = "400",
                Errors = new List<Errors> { new() { ErrorMessage = errorMessage } }
                // isError will automatically be true due to Errors collection
            };
        }

        public async Task<Result<UnassignRulesResultDto>> UnassignRulesAsync(Guid userId, UnassignRulesDto dto, CancellationToken ct = default)
        {
            using var scope = _logger.BeginScope("UnassignRules user={UserId}, school={SchoolId}", userId, dto.SchoolId);
            var sw = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                if (userId == Guid.Empty)
                    return CreateValidationErrorResult<UnassignRulesResultDto>("userId is required.", "userId is required.");
                if (dto is null)
                    return CreateValidationErrorResult<UnassignRulesResultDto>("Request body is required.", "Request body is required.");
                if (dto.SchoolId <= 0)
                    return CreateValidationErrorResult<UnassignRulesResultDto>("schoolId is required.", "schoolId is required.");
                if (dto.RuleIds is null || dto.RuleIds.Count == 0)
                    return CreateValidationErrorResult<UnassignRulesResultDto>("At least one ruleId is required.", "At least one ruleId is required.");

                // Validate admin + user via SMS and school membership
                var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId, ct);
                if (!adminCheck.Ok)
                    return CreateValidationErrorResult<UnassignRulesResultDto>(adminCheck.Message, adminCheck.Message);

                var userCheck = await ValidateSmsUserAsync(userId, dto.SchoolId);
                if (!userCheck.Ok)
                    return CreateValidationErrorResult<UnassignRulesResultDto>(userCheck.Message, userCheck.Message);

                // Get matching assignments
                var distinctRuleIds = dto.RuleIds.Distinct().ToList();

                var toDelete = await _db.Set<AssignRule>()
                    .Where(ar => ar.SchoolId == dto.SchoolId
                                 && ar.UserId == userId
                                 && distinctRuleIds.Contains(ar.RuleId))
                    .ToListAsync(ct);

                if (toDelete.Count == 0)
                {
                    sw.Stop();
                    _logger.LogInformation("No matching assignments to delete (user={UserId}, school={SchoolId}, ruleIds=[{RuleIds}]) in {Elapsed}ms",
                        userId, dto.SchoolId, string.Join(",", distinctRuleIds), sw.ElapsedMilliseconds);

                    return CreateSuccessResult(new UnassignRulesResultDto
                    {
                        UserId = userId,
                        DeletedCount = 0,
                        DeletedAssignRuleIds = new List<int>()
                    }, "No matching assigned rules found to unassign");
                }

                var deletedIds = toDelete.Select(x => x.Id).ToList();

                using var tx = await _db.Database.BeginTransactionAsync(ct);
                try
                {
                    _db.RemoveRange(toDelete);
                    await _db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                }
                catch
                {
                    await tx.RollbackAsync(ct);
                    throw;
                }

                sw.Stop();
                _logger.LogInformation("Unassigned {Count} rules for user={UserId} (schoolId={SchoolId}) in {Elapsed}ms. AssignRuleIds=[{Ids}]",
                    deletedIds.Count, userId, dto.SchoolId, sw.ElapsedMilliseconds, string.Join(",", deletedIds));

                return CreateSuccessResult(new UnassignRulesResultDto
                {
                    UserId = userId,
                    DeletedCount = deletedIds.Count,
                    DeletedAssignRuleIds = deletedIds
                }, $"Unassigned {deletedIds.Count} rule(s)");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                sw.Stop();
                _logger.LogError(ex, "Error unassigning rules for user={UserId}, schoolId={SchoolId} after {Elapsed}ms",
                    userId, dto.SchoolId, sw.ElapsedMilliseconds);

                return CreateErrorResult<UnassignRulesResultDto>("Failed to unassign rules", ex.Message);
            }
        }
    }

}

