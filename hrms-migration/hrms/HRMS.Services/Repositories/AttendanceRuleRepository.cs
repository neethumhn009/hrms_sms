using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO;
using HRMS.Entity.DTO.AttendanceRuleDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using iText.Commons.Actions.Contexts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Repositories
{
    public class AttendanceRuleRepository : IAttendanceRuleRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<AttendanceRuleRepository> _logger;

        public AttendanceRuleRepository(ApplicationDbContext context, IGenericUserClientRepository userClient, ILogger<AttendanceRuleRepository> logger)
        {
            _context = context;
            _userClient = userClient;
            _logger = logger;
        }
        

        private int GetRuleNameMaxLengthOrDefault(int fallback = 200)
            {
                var entityType = _context.Model.FindEntityType(typeof(AttendanceRule));
                var prop = entityType?.FindProperty(nameof(AttendanceRule.RuleName));
                // GetMaxLength is the EF Core extension that reflects HasMaxLength / [MaxLength]
                var maxLen = prop?.GetMaxLength();
                return maxLen ?? fallback; // sensibly default if model metadata is missing
            }

        private Result<T> RuleNameValidationResult<T>(string? ruleName, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(ruleName))
                return CreateValidationErrorResult<T>("ruleName is required.", "ruleName is required.");

            if (ruleName.Length > maxLen)
                return CreateValidationErrorResult<T>(
                    $"ruleName cannot exceed {maxLen} characters.",
                    $"ruleName cannot exceed {maxLen} characters."
                );

            return new Result<T> { Success = true }; // pass
        }

        public async Task<Result<IEnumerable<AttendanceRuleResponseDto>>> GetAllAsync(Guid adminId, int schoolId, int? filterSchoolId = null)
        {
            _logger.LogInformation("Retrieving all attendance rules (adminId={AdminId}, schoolId={SchoolId}, filterSchoolId={FilterSchoolId})",
                adminId, schoolId, filterSchoolId);

            try
            {
                // ---- Basic validation
                if (schoolId <= 0)
                    return CreateValidationErrorResult<IEnumerable<AttendanceRuleResponseDto>>("schoolId is required.", "schoolId is required.");

                if (adminId == Guid.Empty)
                    return CreateValidationErrorResult<IEnumerable<AttendanceRuleResponseDto>>("adminId is required.", "adminId is required.");

                // ---- SMS admin + role validation
                var (ok, message) = await AssertHrmsAdminAsync(adminId, schoolId, CancellationToken.None);
                if (!ok)
                    return CreateValidationErrorResult<IEnumerable<AttendanceRuleResponseDto>>(message, message);

                // ---- Scope to school
                var effectiveSchoolId = filterSchoolId ?? schoolId;

                // ---- Query (latest first)
                // NOTE: If you have UpdatedAt/ModifiedAt/CreatedAt columns, prefer them here.
                // Using Id desc as a reliable fallback for "latest".
                var rulesQuery = _context.AttendanceRules
                    .AsNoTracking()
                    .Where(r => r.SchoolId == effectiveSchoolId)
                    .OrderByDescending(r => r.Id);

                var rules = await rulesQuery.ToListAsync();

                _logger.LogInformation("Successfully retrieved {Count} attendance rules for schoolId={SchoolId}", rules.Count, effectiveSchoolId);

                // ---- Map to Response DTOs (new shape; no legacy fields)
                var response = rules.Select(r => new AttendanceRuleResponseDto
                {
                    Id = r.Id,
                    SchoolId = r.SchoolId,
                    RuleName = r.RuleName,
                    Description = r.Description,

                    InTime = r.InTime,
                    OutTime = r.OutTime,

                    EnableAnomalyTracking = r.EnableAnomalyTracking,
                    AnomalyDeductionPerAnomaly = r.AnomalyDeductionPerAnomaly,

                    AbsentDeductionPerAbsent = r.AbsentDeductionPerAbsent,

                    InGracePeriod = r.InGracePeriod,
                    OutGracePeriod = r.OutGracePeriod,
                    FullHours = r.FullHours,
                    FullMinutes = r.FullMinutes,
                    HalfHours = r.HalfHours,
                    HalfMinutes = r.HalfMinutes,

                    EnableOverTime = r.EnableOverTime
                });

                return CreateSuccessResult(response, "Attendance rules retrieved successfully.", "200");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving all attendance rules");
                return CreateErrorResult<IEnumerable<AttendanceRuleResponseDto>>("Failed to retrieve attendance rules", ex.Message);
            }
        }

        public async Task<AttendanceRule> GetByIdAsync(int id)
        {
            _logger.LogInformation("Retrieving attendance rule with ID {AttendanceRuleId}", id);

            try
            {
                var rule = await _context.AttendanceRules.FindAsync(id);

                if (rule == null)
                {
                    _logger.LogWarning("Attendance rule with ID {AttendanceRuleId} not found", id);
                }
                else
                {
                    _logger.LogInformation("Successfully retrieved attendance rule with ID {AttendanceRuleId}: {RuleName}", 
                        id, rule.RuleName);
                }

                return rule;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving attendance rule with ID {AttendanceRuleId}", id);
                throw;
            }
        }

        public async Task<Result<AttendanceRuleResponseDto>> AddAsync(AttendanceRuleRequestDto dto)
        {
            _logger.LogInformation("Creating new attendance rule with name '{RuleName}'", dto.RuleName);

            try
            {
                // ---- Basic request validation
                if (dto.SchoolId <= 0)
                    return CreateValidationErrorResult<AttendanceRuleResponseDto>("schoolId is required.", "schoolId is required.");

                if (dto.AdminId == Guid.Empty)
                    return CreateValidationErrorResult<AttendanceRuleResponseDto>("adminId is required.", "adminId is required.");

                // ---- SMS admin + role validation (hrms_admin | super_admin | it_head)
                var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId, CancellationToken.None);
                if (!adminCheck.Ok)
                    return CreateValidationErrorResult<AttendanceRuleResponseDto>(adminCheck.Message, adminCheck.Message);

                var maxLen = GetRuleNameMaxLengthOrDefault();
                var nameCheck = RuleNameValidationResult<AttendanceRuleResponseDto>(dto.RuleName, maxLen);
                if (!nameCheck.Success) return nameCheck;
                // ---- Map entity (uses your new anomaly/absent fields)
                var entity = new AttendanceRule
                {
                    RuleName = dto.RuleName,
                    Description = dto.Description,
                    SchoolId = dto.SchoolId,
                    AdminId = dto.AdminId,

                    InTime = dto.InTime,
                    OutTime = dto.OutTime,

                    EnableAnomalyTracking = dto.EnableAnomalyTracking,
                    AnomalyDeductionPerAnomaly = dto.EnableAnomalyTracking ? dto.AnomalyDeductionPerAnomaly : null,

                    AbsentDeductionPerAbsent = dto.AbsentDeductionPerAbsent,

                    InGracePeriod = dto.InGracePeriod,
                    OutGracePeriod = dto.OutGracePeriod,
                    FullHours = dto.FullHours,
                    FullMinutes = dto.FullMinutes,
                    HalfHours = dto.HalfHours,
                    HalfMinutes = dto.HalfMinutes,

                    EnableOverTime = dto.EnableOverTime
                };

                _context.AttendanceRules.Add(entity);
                await _context.SaveChangesAsync();

                _logger.LogInformation(
                    "Successfully created attendance rule with ID {AttendanceRuleId} and name '{RuleName}'. InTime: {InTime}, OutTime: {OutTime}",
                    entity.Id, entity.RuleName, entity.InTime, entity.OutTime);

                // ---- Build response DTO (mirror the new shape)
                var response = new AttendanceRuleResponseDto
                {
                    Id = entity.Id,
                    SchoolId = entity.SchoolId,
                    RuleName = entity.RuleName,
                    Description = entity.Description,

                    InTime = entity.InTime,
                    OutTime = entity.OutTime,

                    EnableAnomalyTracking = entity.EnableAnomalyTracking,
                    AnomalyDeductionPerAnomaly = entity.AnomalyDeductionPerAnomaly,

                    AbsentDeductionPerAbsent = entity.AbsentDeductionPerAbsent,

                    InGracePeriod = entity.InGracePeriod,
                    OutGracePeriod = entity.OutGracePeriod,
                    FullHours = entity.FullHours,
                    FullMinutes = entity.FullMinutes,
                    HalfHours = entity.HalfHours,
                    HalfMinutes = entity.HalfMinutes,

                    EnableOverTime = entity.EnableOverTime
                };

                return CreateSuccessResult(response, "Attendance rule created successfully", "201");
            }
            catch (DbUpdateException dbEx)
            {
                // In case something else fails at DB level, still return a friendly message
                _logger.LogError(dbEx, "Error creating attendance rule '{RuleName}'", dto.RuleName);
                return CreateValidationErrorResult<AttendanceRuleResponseDto>(
                    "Invalid data. Please check the inputs (Rule name and Description length).",
                    "A database error occurred while saving the attendance rule."
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating attendance rule with name '{RuleName}'", dto.RuleName);
                return CreateErrorResult<AttendanceRuleResponseDto>("Failed to create attendance rule", ex.Message);
            }
        }


        public async Task<Result<AttendanceRuleResponseDto>> UpdateAsync(AttendanceRule entity, Guid adminId, int schoolId)
        {
            _logger.LogInformation("Updating attendance rule with ID {AttendanceRuleId}", entity.Id);

            try
            {
                // --- Basic request validation
                if (schoolId <= 0)
                    return CreateValidationErrorResult<AttendanceRuleResponseDto>("schoolId is required.", "schoolId is required.");

                if (adminId == Guid.Empty)
                    return CreateValidationErrorResult<AttendanceRuleResponseDto>("adminId is required.", "adminId is required.");

                // --- SMS admin + role validation
                var (ok, message) = await AssertHrmsAdminAsync(adminId, schoolId, CancellationToken.None);
                if (!ok)
                    return CreateValidationErrorResult<AttendanceRuleResponseDto>(message, message);

                // --- Ensure entity belongs to the same school
                if (entity.SchoolId != schoolId)
                {
                    _logger.LogWarning("SchoolId mismatch for update. Id: {Id}, EntitySchoolId: {EntitySchoolId}, RequestSchoolId: {SchoolId}",
                        entity.Id, entity.SchoolId, schoolId);

                    return new Result<AttendanceRuleResponseDto>
                    {
                        Success = false,
                        Message = "Mismatched schoolId for this attendance rule.",
                        StatusCode = "403"
                    };
                }

                

                var maxLen = GetRuleNameMaxLengthOrDefault();
                var nameCheck = RuleNameValidationResult<AttendanceRuleResponseDto>(entity.RuleName, maxLen);
                if (!nameCheck.Success) return nameCheck;

                // --- Record updater
                entity.RuleName = entity.RuleName.Trim();
                entity.AdminId = adminId;

                _context.AttendanceRules.Update(entity);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully updated attendance rule with ID {AttendanceRuleId}: {RuleName}",
                    entity.Id, entity.RuleName);

                // --- Build response DTO
                var response = new AttendanceRuleResponseDto
                {
                    Id = entity.Id,
                    SchoolId = entity.SchoolId,
                    RuleName = entity.RuleName,
                    Description = entity.Description,
                    InTime = entity.InTime,
                    OutTime = entity.OutTime,

                    EnableAnomalyTracking = entity.EnableAnomalyTracking,
                    AnomalyDeductionPerAnomaly = entity.AnomalyDeductionPerAnomaly,

                    AbsentDeductionPerAbsent = entity.AbsentDeductionPerAbsent,

                    InGracePeriod = entity.InGracePeriod,
                    OutGracePeriod = entity.OutGracePeriod,
                    FullHours = entity.FullHours,
                    FullMinutes = entity.FullMinutes,
                    HalfHours = entity.HalfHours,
                    HalfMinutes = entity.HalfMinutes,

                    EnableOverTime = entity.EnableOverTime
                };

                return CreateSuccessResult(response, "Attendance rule updated successfully.", "200");
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Error updating attendance rule with ID {AttendanceRuleId}", entity.Id);
                return CreateValidationErrorResult<AttendanceRuleResponseDto>(
                    "Invalid data. Please check the inputs (Rule name and Description length).",
                    "A database error occurred while saving the attendance rule."
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating attendance rule with ID {AttendanceRuleId}", entity.Id);
                return CreateErrorResult<AttendanceRuleResponseDto>("Failed to update attendance rule", ex.Message);
            }
        }


        // Add method to check if rule is assigned to users
        public async Task<(bool IsAssigned, int AssignmentCount, List<string> AssignedUserNames)> CheckRuleAssignmentAsync(int ruleId)
        {
            _logger.LogInformation("Checking assignment status for attendance rule {AttendanceRuleId}", ruleId);

            try
            {
                var assignments = await _context.AssignAttendanceRules
                    .Where(a => a.AttendanceRuleId == ruleId)
                    .ToListAsync();

                if (!assignments.Any())
                {
                    _logger.LogDebug("Attendance rule {AttendanceRuleId} is not assigned to any users", ruleId);
                    return (false, 0, new List<string>());
                }

                _logger.LogDebug("Attendance rule {AttendanceRuleId} is assigned to {AssignmentCount} targets", 
                    ruleId, assignments.Count);

                // Get user details for assigned users
                var userIds = assignments.Where(a => a.UserId.HasValue).Select(a => a.UserId.Value).ToList();
                var userDetails = await GetUserDetailsBatch(userIds);
                
                var assignedUserNames = assignments
                    .Where(a => a.UserId.HasValue && userDetails.ContainsKey(a.UserId.Value))
                    .Select(a => userDetails[a.UserId.Value].FullName)
                    .ToList();

                // Add designation-based assignments
                var designationAssignments = assignments.Where(a => !a.UserId.HasValue).Count();
                if (designationAssignments > 0)
                {
                    assignedUserNames.Add($"{designationAssignments} designation-based assignment(s)");
                }

                _logger.LogInformation("Attendance rule {AttendanceRuleId} has {TotalAssignments} assignments: {UserAssignments} user-specific, {DesignationAssignments} designation-based", 
                    ruleId, assignments.Count, userIds.Count, designationAssignments);

                return (true, assignments.Count, assignedUserNames);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking assignment status for attendance rule {AttendanceRuleId}", ruleId);
                throw;
            }
        }

        public async Task<bool> DeleteAsync(int id)
        {
            _logger.LogInformation("Attempting to delete attendance rule with ID {AttendanceRuleId}", id);

            try
            {
                // 🔥 ENHANCED: Add validation for ID
                if (id <= 0)
                {
                    _logger.LogWarning("Invalid attendance rule ID {AttendanceRuleId} for deletion", id);
                    throw new ArgumentException($"Invalid attendance rule ID: {id}. ID must be greater than 0.", nameof(id));
                }

                var rule = await _context.AttendanceRules.FindAsync(id);
                if (rule == null)
                {
                    _logger.LogWarning("Attendance rule with ID {AttendanceRuleId} not found for deletion", id);
                    return false;
                }

                _logger.LogDebug("Found attendance rule {AttendanceRuleId} '{RuleName}' for deletion", id, rule.RuleName);

                // 🔥 ENHANCED: Check for assignments with better error handling
                try
                {
                    var (isAssigned, assignmentCount, assignedUserNames) = await CheckRuleAssignmentAsync(id);
                    if (isAssigned)
                    {
                        _logger.LogWarning("Cannot delete attendance rule {AttendanceRuleId} '{RuleName}' - it is assigned to {AssignmentCount} targets", 
                            id, rule.RuleName, assignmentCount);
                        
                        var userNamesText = assignedUserNames.Any() 
                            ? $" Users/Designations: {string.Join(", ", assignedUserNames.Take(5))}{(assignedUserNames.Count > 5 ? "..." : "")}"
                            : "";
                        
                        throw new InvalidOperationException(
                            $"Cannot delete attendance rule '{rule.RuleName}' because it is currently assigned to {assignmentCount} user(s) or designation(s).{userNamesText} Please remove all assignments before deleting this rule."
                        );
                    }
                }
                catch (InvalidOperationException)
                {
                    // Re-throw assignment validation exceptions
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error checking rule assignments for deletion of attendance rule {AttendanceRuleId}", id);
                    throw new InvalidOperationException($"Unable to verify rule assignments for deletion. Please try again later or contact support.", ex);
                }

                // 🔥 ENHANCED: Check for related records that might prevent deletion
                try
                {
                    // Check for any punch records using this rule (if there's a direct relationship)
                    var relatedPunchesCount = await _context.Punches.CountAsync();
                    _logger.LogDebug("Found {PunchCount} total punch records in system (attendance rule deletion check)", relatedPunchesCount);

                    // Check for any other related entities that might reference this rule
                    var relatedAssignRulesCount = await _context.AssignRules
                        .Where(ar => ar.RuleId == id)
                        .CountAsync();

                    if (relatedAssignRulesCount > 0)
                    {
                        _logger.LogWarning("Cannot delete attendance rule {AttendanceRuleId} - it has {RelatedCount} related assign rule records", 
                            id, relatedAssignRulesCount);
                        throw new InvalidOperationException(
                            $"Cannot delete attendance rule '{rule.RuleName}' because it has {relatedAssignRulesCount} related assignment record(s). Please remove these dependencies first."
                        );
                    }
                }
                catch (InvalidOperationException)
                {
                    // Re-throw business logic exceptions
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error checking related records for attendance rule {AttendanceRuleId} deletion", id);
                    throw new InvalidOperationException($"Unable to verify related records for deletion. Please try again later.", ex);
                }

                _logger.LogDebug("Deleting attendance rule {AttendanceRuleId} with name '{RuleName}' - no blocking dependencies found", 
                    id, rule.RuleName);

                // 🔥 ENHANCED: Perform deletion with transaction safety
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    _context.AttendanceRules.Remove(rule);
                    await _context.SaveChangesAsync();
                    
                    await transaction.CommitAsync();
                    
                    _logger.LogInformation("Successfully deleted attendance rule with ID {AttendanceRuleId} '{RuleName}'", id, rule.RuleName);
                    return true;
                }
                catch (DbUpdateException dbEx)
                {
                    await transaction.RollbackAsync();
                    _logger.LogError(dbEx, "Database error while deleting attendance rule {AttendanceRuleId}", id);
                    
                    // Check for foreign key constraint violations
                    var errorMessage = dbEx.InnerException?.Message ?? dbEx.Message;
                    if (errorMessage.Contains("FOREIGN KEY constraint") || errorMessage.Contains("REFERENCE constraint"))
                    {
                        throw new InvalidOperationException(
                            $"Cannot delete attendance rule '{rule.RuleName}' because it is referenced by other records in the system. Please remove all related data first.", dbEx);
                    }
                    
                    throw new InvalidOperationException($"Database error occurred while deleting attendance rule '{rule.RuleName}'. Please try again later or contact support.", dbEx);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    _logger.LogError(ex, "Unexpected error during transaction for deleting attendance rule {AttendanceRuleId}", id);
                    throw new InvalidOperationException($"Failed to delete attendance rule '{rule.RuleName}' due to an unexpected error. Please try again later or contact support.", ex);
                }
            }
            catch (ArgumentException)
            {
                // Re-throw validation exceptions with original message
                throw;
            }
            catch (InvalidOperationException)
            {
                // Re-throw business logic exceptions with original message
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error deleting attendance rule with ID {AttendanceRuleId}", id);
                throw new InvalidOperationException($"An unexpected error occurred while deleting the attendance rule. Please try again later or contact support.", ex);
            }
        }

        // Force delete method (if needed for admin operations)
        public async Task<bool> ForceDeleteAsync(int id)
        {
            _logger.LogWarning("Force deleting attendance rule with ID {AttendanceRuleId} - this will remove all assignments", id);

            try
            {
                var rule = await _context.AttendanceRules.FindAsync(id);
                if (rule == null)
                {
                    _logger.LogWarning("Attendance rule with ID {AttendanceRuleId} not found for force deletion", id);
                    return false;
                }

                // Remove all assignments first
                var assignments = await _context.AssignAttendanceRules
                    .Where(a => a.AttendanceRuleId == id)
                    .ToListAsync();

                if (assignments.Any())
                {
                    _logger.LogWarning("Force deleting {AssignmentCount} assignments for attendance rule {AttendanceRuleId}", 
                        assignments.Count, id);
                    _context.AssignAttendanceRules.RemoveRange(assignments);
                }

                // Remove the rule
                _context.AttendanceRules.Remove(rule);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully force deleted attendance rule with ID {AttendanceRuleId} and {AssignmentCount} assignments", 
                    id, assignments.Count);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error force deleting attendance rule with ID {AttendanceRuleId}", id);
                throw;
            }
        }

        // Assign Attendance Rule
        public async Task<IEnumerable<AssignAttendanceRule>> GetAssignedRulesAsync(int desigId)
        {
            _logger.LogInformation("Retrieving assigned attendance rules for designation {DesignationId}", desigId);

            try
            {
                var assignedRules = await _context.AssignAttendanceRules
                    .Where(a => a.DesignationId == desigId)
                    .Include(a => a.AttendanceRule)
                    .ToListAsync();

                _logger.LogInformation("Successfully retrieved {Count} assigned attendance rules for designation {DesignationId}", 
                    assignedRules.Count, desigId);

                return assignedRules;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving assigned attendance rules for designation {DesignationId}", desigId);
                throw;
            }
        }

        // 🔥 ENHANCED: Improved method to handle user-specific and designation-based assignments
        public async Task<IEnumerable<AssignAttendanceRule>> GetAssignedRulesAsync(Guid? userId, int? desigId)
        {
            _logger.LogInformation("Retrieving assigned attendance rules for userId={UserId}, designationId={DesignationId}",
                userId, desigId);

            try
            {
                var query = _context.AssignAttendanceRules
                    .Include(a => a.AttendanceRule)
                    .AsQueryable();

                // 🔥 FIXED: Improved filtering logic based on available parameters
                if (userId.HasValue && desigId.HasValue)
                {
                    // Both parameters provided: get rules assigned to user OR to their designation (without specific userId)
                    query = query.Where(a =>
                        (a.UserId.HasValue && a.UserId == userId) ||
                        (a.DesignationId == desigId && !a.UserId.HasValue)); // 🔥 FIXED: Added !a.UserId.HasValue

                    _logger.LogDebug("Applied combined filter for userId={UserId} OR designationId={DesignationId} (designation-only)", userId.Value, desigId.Value);
                }
                else if (userId.HasValue)
                {
                    // Only userId provided: get user-specific assignments AND their designation assignments

                    // First, try to get user's designation from the user service
                    int? userDesignationId = null;
                    try
                    {
                        var userResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                        if (userResult?.Success == true && userResult.Data?.DesignationId.HasValue == true)
                        {
                            userDesignationId = userResult.Data.DesignationId.Value;
                            _logger.LogDebug("Retrieved user's designation ID: {DesignationId} for user {UserId}", userDesignationId, userId);
                        }
                        else
                        {
                            _logger.LogWarning("Could not retrieve designation for user {UserId}, will only return user-specific assignments", userId);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error retrieving user designation for {UserId}, will only return user-specific assignments", userId);
                    }

                    // 🔥 FIXED: Apply filter for user-specific assignments and designation assignments WITHOUT specific userId
                    if (userDesignationId.HasValue)
                    {
                        query = query.Where(a =>
                            (a.UserId.HasValue && a.UserId == userId) ||
                            (a.DesignationId == userDesignationId && !a.UserId.HasValue)); // 🔥 FIXED: Added !a.UserId.HasValue

                        _logger.LogDebug("Applied filter for userId={UserId} OR designation-only assignments for designationId={DesignationId}", userId.Value, userDesignationId.Value);
                    }
                    else
                    {
                        // Only get user-specific assignments if we can't determine their designation
                        query = query.Where(a => a.UserId.HasValue && a.UserId == userId);
                        _logger.LogDebug("Applied user-specific filter only for userId={UserId}", userId.Value);
                    }
                }
                else if (desigId.HasValue)
                {
                    // 🔥 FIXED: Only designation provided: get rules assigned to that designation without specific userId
                    query = query.Where(a => a.DesignationId == desigId && !a.UserId.HasValue); // 🔥 FIXED: Added !a.UserId.HasValue
                    _logger.LogDebug("Applied designation-only filter for designationId={DesignationId}", desigId.Value);
                }
                else
                {
                    // Neither parameter provided: this should be handled by the controller validation
                    _logger.LogWarning("GetAssignedRulesAsync called without userId or designationId parameters");
                    return Enumerable.Empty<AssignAttendanceRule>();
                }

                // Order by effective date (most recent first) and rule name for consistency
                var assignedRules = await query
                    .OrderByDescending(a => a.EffectiveDate)
                    .ThenBy(a => a.AttendanceRule.RuleName)
                    .ToListAsync();

                _logger.LogInformation("Successfully retrieved {Count} assigned attendance rules with filters userId={UserId}, designationId={DesignationId}",
                    assignedRules.Count, userId, desigId);

                return assignedRules;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving assigned attendance rules for userId={UserId}, designationId={DesignationId}",
                    userId, desigId);
                throw;
            }
        }

        // 🔥 ENHANCED: New method to get effective attendance rule for a specific user
        public async Task<AssignAttendanceRule?> GetEffectiveAttendanceRuleForUserAsync(Guid userId)
        {
            _logger.LogInformation("Retrieving effective attendance rule for user {UserId}", userId);

            try
            {
                // Get user's designation
                int? userDesignationId = null;
                try
                {
                    var userResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                    if (userResult?.Success == true && userResult.Data?.DesignationId.HasValue == true)
                    {
                        userDesignationId = userResult.Data.DesignationId.Value;
                        _logger.LogDebug("User {UserId} has designation ID: {DesignationId}", userId, userDesignationId);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error retrieving user designation for effective rule lookup for user {UserId}", userId);
                }

                var query = _context.AssignAttendanceRules
                    .Include(a => a.AttendanceRule)
                    .Where(a => a.EffectiveDate <= DateTime.UtcNow) // Only consider rules that are currently effective
                    .AsQueryable();

                // Priority order: 
                // 1. User-specific assignments (highest priority)
                // 2. Designation-based assignments (if no user-specific rule found)
                var effectiveRule = await query
                    .Where(a => a.UserId.HasValue && a.UserId == userId)
                    .OrderByDescending(a => a.EffectiveDate)
                    .FirstOrDefaultAsync();

                if (effectiveRule == null && userDesignationId.HasValue)
                {
                    // No user-specific rule found, look for designation-based rule
                    effectiveRule = await query
                        .Where(a => a.DesignationId == userDesignationId)
                        .OrderByDescending(a => a.EffectiveDate)
                        .FirstOrDefaultAsync();
                    
                    _logger.LogDebug("Using designation-based rule for user {UserId}, designation {DesignationId}", userId, userDesignationId);
                }

                if (effectiveRule != null)
                {
                    _logger.LogInformation("Found effective attendance rule {RuleId} for user {UserId}: {RuleName}", 
                        effectiveRule.AttendanceRuleId, userId, effectiveRule.AttendanceRule?.RuleName);
                }
                else
                {
                    _logger.LogWarning("No effective attendance rule found for user {UserId}", userId);
                }

                return effectiveRule;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving effective attendance rule for user {UserId}", userId);
                throw;
            }
        }

        // 🔥 ENHANCED: Method to get all users affected by a specific attendance rule
        public async Task<IEnumerable<Guid>> GetUsersAffectedByRuleAsync(int attendanceRuleId)
        {
            _logger.LogInformation("Retrieving users affected by attendance rule {AttendanceRuleId}", attendanceRuleId);

            try
            {
                var assignments = await _context.AssignAttendanceRules
                    .Where(a => a.AttendanceRuleId == attendanceRuleId)
                    .ToListAsync();

                var affectedUserIds = new HashSet<Guid>();

                // Add directly assigned users
                foreach (var assignment in assignments.Where(a => a.UserId.HasValue))
                {
                    affectedUserIds.Add(assignment.UserId.Value);
                }

                // Add users from designation-based assignments
                var designationIds = assignments.Where(a => !a.UserId.HasValue).Select(a => a.DesignationId).Distinct().ToList();
                
                if (designationIds.Any())
                {
                    try
                    {
                        // Note: This would require an API endpoint to get users by designation
                        // For now, we'll log this requirement
                        _logger.LogDebug("Found {Count} designation-based assignments for rule {RuleId}. " +
                            "Additional API endpoint needed to resolve users by designation.", 
                            designationIds.Count, attendanceRuleId);
                        
                        // TODO: Implement when user service provides endpoint to get users by designation
                        // var usersInDesignations = await GetUsersByDesignationsAsync(designationIds);
                        // foreach (var userId in usersInDesignations)
                        // {
                        //     affectedUserIds.Add(userId);
                        // }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error resolving users from designation assignments for rule {AttendanceRuleId}", attendanceRuleId);
                    }
                }

                _logger.LogInformation("Found {Count} users directly affected by attendance rule {AttendanceRuleId}", 
                    affectedUserIds.Count, attendanceRuleId);

                return affectedUserIds;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving users affected by attendance rule {AttendanceRuleId}", attendanceRuleId);
                throw;
            }
        }

        // 🔥 ENHANCED: Improved assignment method with proper business rule validation
        public async Task<AssignAttendanceRule> AssignRuleAsync(AssignAttendanceRule assignRule)
        {
            _logger.LogInformation("Assigning attendance rule {AttendanceRuleId} to userId={UserId}, designationId={DesignationId}",
                assignRule.AttendanceRuleId, assignRule.UserId, assignRule.DesignationId);

            try
            {
                // Validate attendance rule exists
                var attendanceRule = await _context.AttendanceRules.FindAsync(assignRule.AttendanceRuleId);
                if (attendanceRule == null)
                {
                    _logger.LogWarning("Attendance rule {AttendanceRuleId} not found", assignRule.AttendanceRuleId);
                    throw new ArgumentException($"Attendance rule with ID {assignRule.AttendanceRuleId} does not exist.",
                        nameof(assignRule.AttendanceRuleId));
                }

                // Validate user exists if UserId is provided
                if (assignRule.UserId.HasValue)
                {
                    var userResult = await _userClient.GetAsync<Result<UserResponse>>(
                        $"{ApiConstants.GetUserDetails}/{assignRule.UserId}"
                    );

                    if (userResult?.Success != true || userResult.Data?.Id == null)
                    {
                        _logger.LogWarning("User {UserId} not found or invalid", assignRule.UserId);
                        throw new ArgumentException($"User with ID {assignRule.UserId} does not exist or is invalid.",
                            nameof(assignRule.UserId));
                    }

                    // 🔥 NEW: Check if user is Active
                    if (userResult.Data.Status != UserStatus.Active)
                    {
                        _logger.LogWarning("User {UserId} has status {Status}, only Active users can be assigned attendance rules",
                            assignRule.UserId, userResult.Data.Status);
                        throw new InvalidOperationException(
                            $"Cannot assign attendance rule to inactive user. Only Active users can be assigned to attendance rules. User status: {userResult.Data.Status}");
                    }

                    _logger.LogDebug("Validated user {UserId}: {UserName} with status {Status}",
                        assignRule.UserId, BuildFullName(userResult.Data), userResult.Data.Status);
                }

                // 🔥 ENHANCED: Business Rule Validation - Only one active attendance rule per user
                if (assignRule.UserId.HasValue)
                {
                    // Check for any existing attendance rule assignments for this user
                    var existingUserAssignments = await _context.AssignAttendanceRules
                        .Include(a => a.AttendanceRule)
                        .Where(a => a.UserId == assignRule.UserId)
                        .ToListAsync();

                    if (existingUserAssignments.Any())
                    {
                        var existingRuleNames = existingUserAssignments
                            .Where(a => a.AttendanceRule != null)
                            .Select(a => $"'{a.AttendanceRule.RuleName}' (ID: {a.AttendanceRuleId})")
                            .ToList();

                        var ruleNamesText = existingRuleNames.Any()
                            ? string.Join(", ", existingRuleNames)
                            : "Unknown rules";

                        _logger.LogWarning("User {UserId} already has {Count} attendance rule assignment(s): {ExistingRules}. " +
                            "Cannot assign new rule {NewRuleId} '{NewRuleName}'",
                            assignRule.UserId, existingUserAssignments.Count, ruleNamesText,
                            assignRule.AttendanceRuleId, attendanceRule.RuleName);

                        throw new InvalidOperationException(
                            $"User already has an active attendance rule assignment ({ruleNamesText}). " +
                            $"Only one attendance rule can be assigned to a user at a time. " +
                            $"Please remove the existing assignment before assigning '{attendanceRule.RuleName}'.");
                    }

                    _logger.LogDebug("No existing user-specific assignments found for user {UserId}", assignRule.UserId);
                }

                // 🔥 ENHANCED: Check for exact duplicate assignments (same rule + same target)
                var exactDuplicateAssignment = await _context.AssignAttendanceRules
                    .Where(a => a.AttendanceRuleId == assignRule.AttendanceRuleId &&
                               a.UserId == assignRule.UserId &&
                               a.DesignationId == assignRule.DesignationId)
                    .FirstOrDefaultAsync();

                if (exactDuplicateAssignment != null)
                {
                    _logger.LogWarning("Exact duplicate assignment detected: Attendance rule {AttendanceRuleId} is already assigned to userId={UserId}, designationId={DesignationId}",
                        assignRule.AttendanceRuleId, assignRule.UserId, assignRule.DesignationId);
                    throw new InvalidOperationException(
                        $"Attendance rule '{attendanceRule.RuleName}' is already assigned to this user/designation.");
                }

                // 🔥 ENHANCED: Business rule for designation assignments - check if user already has designation-based rule
                if (!assignRule.UserId.HasValue && assignRule.DesignationId > 0)
                {
                    // For designation-based assignments, check if there's already a rule assigned to this designation
                    var existingDesignationAssignment = await _context.AssignAttendanceRules
                        .Include(a => a.AttendanceRule)
                        .Where(a => a.DesignationId == assignRule.DesignationId && !a.UserId.HasValue)
                        .FirstOrDefaultAsync();

                    if (existingDesignationAssignment != null && existingDesignationAssignment.AttendanceRuleId != assignRule.AttendanceRuleId)
                    {
                        _logger.LogWarning("Designation {DesignationId} already has attendance rule {ExistingRuleId} assigned. " +
                            "Cannot assign new rule {NewRuleId}",
                            assignRule.DesignationId, existingDesignationAssignment.AttendanceRuleId, assignRule.AttendanceRuleId);

                        var existingRuleName = existingDesignationAssignment.AttendanceRule?.RuleName ?? "Unknown Rule";
                        throw new InvalidOperationException(
                            $"This designation already has an attendance rule assignment ('{existingRuleName}'). " +
                            $"Only one attendance rule can be assigned to a designation at a time. " +
                            $"Please remove the existing assignment before assigning '{attendanceRule.RuleName}'.");
                    }
                }

                // Set effective date if not provided
                if (!assignRule.EffectiveDate.HasValue)
                {
                    assignRule.EffectiveDate = DateTime.UtcNow;
                }

                _context.AssignAttendanceRules.Add(assignRule);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully assigned attendance rule {AttendanceRuleId} '{RuleName}' with assignment ID {AssignmentId} to userId={UserId}, designationId={DesignationId}",
                    assignRule.AttendanceRuleId, attendanceRule.RuleName, assignRule.Id, assignRule.UserId, assignRule.DesignationId);

                return assignRule;
            }
            catch (ArgumentException)
            {
                // Re-throw validation exceptions
                throw;
            }
            catch (InvalidOperationException)
            {
                // Re-throw business logic exceptions
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error assigning attendance rule {AttendanceRuleId} to userId={UserId}, designationId={DesignationId}",
                    assignRule.AttendanceRuleId, assignRule.UserId, assignRule.DesignationId);
                throw;
            }
        }

        // 🔥 NEW: Method to replace an existing attendance rule assignment
        public async Task<AssignAttendanceRule> ReplaceUserAttendanceRuleAsync(Guid userId, int newAttendanceRuleId, DateTime? effectiveDate = null)
        {
            _logger.LogInformation("Replacing attendance rule for user {UserId} with new rule {NewRuleId}", userId, newAttendanceRuleId);

            try
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                
                try
                {
                    // Remove existing user-specific assignments
                    var existingAssignments = await _context.AssignAttendanceRules
                        .Where(a => a.UserId == userId)
                        .ToListAsync();

                    if (existingAssignments.Any())
                    {
                        _logger.LogDebug("Removing {Count} existing assignments for user {UserId}", existingAssignments.Count, userId);
                        _context.AssignAttendanceRules.RemoveRange(existingAssignments);
                        await _context.SaveChangesAsync();
                    }

                    // Create new assignment
                    var newAssignment = new AssignAttendanceRule
                    {
                        UserId = userId,
                        AttendanceRuleId = newAttendanceRuleId,
                        DesignationId = 0, // Default for user-specific assignments
                        EffectiveDate = effectiveDate ?? DateTime.UtcNow
                    };

                    // Validate the new rule exists
                    var attendanceRule = await _context.AttendanceRules.FindAsync(newAttendanceRuleId);
                    if (attendanceRule == null)
                    {
                        throw new ArgumentException($"Attendance rule with ID {newAttendanceRuleId} does not exist.");
                    }

                    _context.AssignAttendanceRules.Add(newAssignment);
                    await _context.SaveChangesAsync();

                    await transaction.CommitAsync();

                    _logger.LogInformation("Successfully replaced attendance rule for user {UserId} with rule {NewRuleId} '{RuleName}'", 
                        userId, newAttendanceRuleId, attendanceRule.RuleName);

                    return newAssignment;
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error replacing attendance rule for user {UserId} with rule {NewRuleId}", userId, newAttendanceRuleId);
                throw;
            }
        }

        // 🔥 NEW: Method to check if user can be assigned a new rule
        public async Task<(bool CanAssign, string? ConflictMessage, List<AssignAttendanceRule> ExistingAssignments)> CheckUserAssignmentEligibilityAsync(Guid userId, int attendanceRuleId)
        {
            _logger.LogDebug("Checking assignment eligibility for user {UserId} and rule {AttendanceRuleId}", userId, attendanceRuleId);

            try
            {
                // Check if user exists
                var userResult = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                if (userResult?.Success != true || userResult.Data?.Id == null)
                {
                    return (false, $"User with ID {userId} does not exist or is invalid.", new List<AssignAttendanceRule>());
                }

                // 🔥 NEW: Check if user is Active
                if (userResult.Data.Status != UserStatus.Active)
                {
                    return (false, $"Cannot assign attendance rule to inactive user. Only Active users can be assigned. Current user status: {userResult.Data.Status}", new List<AssignAttendanceRule>());
                }

                // Check if attendance rule exists
                var attendanceRule = await _context.AttendanceRules.FindAsync(attendanceRuleId);
                if (attendanceRule == null)
                {
                    return (false, $"Attendance rule with ID {attendanceRuleId} does not exist.", new List<AssignAttendanceRule>());
                }

                // Check for existing assignments
                var existingAssignments = await _context.AssignAttendanceRules
                    .Include(a => a.AttendanceRule)
                    .Where(a => a.UserId == userId)
                    .ToListAsync();

                if (!existingAssignments.Any())
                {
                    return (true, null, existingAssignments);
                }

                // Check if trying to assign the same rule
                var sameRuleAssignment = existingAssignments.FirstOrDefault(a => a.AttendanceRuleId == attendanceRuleId);
                if (sameRuleAssignment != null)
                {
                    return (false, $"Attendance rule '{attendanceRule.RuleName}' is already assigned to this user.", existingAssignments);
                }

                // User has different rule(s) assigned
                var existingRuleNames = existingAssignments
                    .Where(a => a.AttendanceRule != null)
                    .Select(a => a.AttendanceRule.RuleName)
                    .ToList();

                var conflictMessage = existingRuleNames.Any() 
                    ? $"User already has attendance rule(s) assigned: {string.Join(", ", existingRuleNames)}. Only one rule can be assigned per user."
                    : "User already has attendance rule assignments. Only one rule can be assigned per user.";

                return (false, conflictMessage, existingAssignments);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking assignment eligibility for user {UserId} and rule {AttendanceRuleId}", userId, attendanceRuleId);
                return (false, "Error validating assignment eligibility. Please try again.", new List<AssignAttendanceRule>());
            }
        }

        public async Task<bool> RemoveAssignedRuleAsync(int id)
        {
            _logger.LogInformation("Removing assigned attendance rule with ID {AssignmentId}", id);

            try
            {
                var rule = await _context.AssignAttendanceRules.FindAsync(id);
                if (rule == null)
                {
                    _logger.LogWarning("Assigned attendance rule with ID {AssignmentId} not found for removal", id);
                    return false;
                }

                _logger.LogDebug("Removing assignment {AssignmentId} for attendance rule {AttendanceRuleId}", 
                    id, rule.AttendanceRuleId);

                _context.AssignAttendanceRules.Remove(rule);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Successfully removed assigned attendance rule with ID {AssignmentId}", id);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error removing assigned attendance rule with ID {AssignmentId}", id);
                throw;
            }
        }

        // BULK ASSIGNMENT METHODS
        public async Task<BulkAssignAttendanceRuleResponseDto> BulkAssignRuleAsync(
    BulkAssignAttendanceRuleRequestDto request)
        {
            _logger.LogInformation(
                "Starting bulk assignment of attendance rule {AttendanceRuleId} to {TotalRequested} targets for SchoolId: {SchoolId}, AdminId: {AdminId}",
                request?.AttendanceRuleId,
                request?.Assignments?.Count,
                request?.SchoolId,
                request?.AdminId);

            var response = new BulkAssignAttendanceRuleResponseDto
            {
                TotalRequested = request?.Assignments?.Count ?? 0,
                ProcessedAt = DateTime.UtcNow,
                Results = new List<BulkAssignmentResult>()
            };

            try
            {
                // Basic null / empty checks
                if (request == null)
                {
                    _logger.LogWarning("Bulk assignment failed: request is null");
                    response.Message = "Request cannot be null";
                    response.Failed = response.TotalRequested;
                    return response;
                }

                if (request.Assignments == null || !request.Assignments.Any())
                {
                    _logger.LogWarning("Bulk assignment failed: no assignments provided");
                    response.Message = "At least one assignment must be provided";
                    response.Failed = response.TotalRequested;
                    return response;
                }

                // 🔥 Validate required fields
                if (request.SchoolId <= 0)
                {
                    _logger.LogWarning("Invalid SchoolId for bulk assignment");
                    response.Message = "schoolId is required and must be greater than 0";
                    response.Failed = response.TotalRequested;
                    return response;
                }

                if (request.AdminId == Guid.Empty)
                {
                    _logger.LogWarning("Invalid AdminId for bulk assignment");
                    response.Message = "adminId is required";
                    response.Failed = response.TotalRequested;
                    return response;
                }

                // 🔥 Validate admin permissions
                var adminCheck = await AssertHrmsAdminAsync(request.AdminId, request.SchoolId, CancellationToken.None);
                if (!adminCheck.Ok)
                {
                    _logger.LogWarning("Admin validation failed for bulk assignment: {Message}", adminCheck.Message);
                    response.Message = adminCheck.Message;
                    response.Failed = response.TotalRequested;
                    return response;
                }

                // Validate attendance rule exists and belongs to the school
                var attendanceRule = await _context.AttendanceRules
                    .FirstOrDefaultAsync(ar => ar.Id == request.AttendanceRuleId && ar.SchoolId == request.SchoolId);

                if (attendanceRule == null)
                {
                    _logger.LogWarning("Attendance rule {AttendanceRuleId} not found for SchoolId {SchoolId}",
                        request.AttendanceRuleId, request.SchoolId);

                    response.Message = $"Attendance rule not found or does not belong to school {request.SchoolId}";
                    response.Failed = response.TotalRequested;
                    return response;
                }

                _logger.LogDebug("Using attendance rule '{RuleName}' for bulk assignment", attendanceRule.RuleName);

                // Collect IDs for batch processing
                var userIds = request.Assignments
                    .Where(a => a.UserId.HasValue)
                    .Select(a => a.UserId.Value)
                    .Distinct()
                    .ToList();

                var designationIds = request.Assignments
                    .Where(a => a.DesignationId.HasValue)
                    .Select(a => a.DesignationId.Value)
                    .Distinct()
                    .ToList();

                _logger.LogDebug(
                    "Bulk assignment targets: {UserCount} users, {DesignationCount} designations",
                    userIds.Count, designationIds.Count);

                // 🔥 Validate all users belong to the same school and are Active
                if (userIds.Any())
                {
                    var invalidUsers = new List<Guid>();

                    foreach (var userId in userIds)
                    {
                        try
                        {
                            var userResult = await _userClient
                                .GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");

                            if (userResult?.Success != true || userResult.Data == null)
                            {
                                invalidUsers.Add(userId);
                                _logger.LogWarning("User {UserId} not found during bulk assignment validation", userId);
                            }
                            else if (userResult.Data.SchoolId != request.SchoolId)
                            {
                                invalidUsers.Add(userId);
                                _logger.LogWarning(
                                    "User {UserId} belongs to school {UserSchoolId}, not {RequestSchoolId}",
                                    userId, userResult.Data.SchoolId, request.SchoolId);
                            }
                            else if (userResult.Data.Status != UserStatus.Active)
                            {
                                invalidUsers.Add(userId);
                                _logger.LogWarning(
                                    "User {UserId} has status {Status}, only Active users can be assigned",
                                    userId, userResult.Data.Status);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex,
                                "Error validating user {UserId} during bulk assignment",
                                userId);
                            invalidUsers.Add(userId);
                        }
                    }

                    if (invalidUsers.Any())
                    {
                        _logger.LogWarning("Found {Count} invalid users during bulk assignment validation",
                            invalidUsers.Count);

                        response.Message =
                            $"Some users are invalid, not found, not in the specified school, or not Active. Invalid user count: {invalidUsers.Count}";
                        response.Failed = response.TotalRequested;
                        return response;
                    }
                }

                // Existing assignments (to handle upsert/replace)
                var existingAssignments = await GetExistingAssignmentsAsync(userIds, designationIds);
                _logger.LogDebug("Found {ExistingCount} existing assignments to check for duplicates / replacements",
                    existingAssignments.Count);

                // User details for reporting
                var userDetails = await GetUserDetailsBatch(userIds);
                _logger.LogDebug("Retrieved details for {UserDetailCount} users", userDetails.Count);

                var successful = 0;
                var failed = 0;
                var skipped = 0;

                foreach (var assignment in request.Assignments)
                {
                    try
                    {
                        // 🔥 Validate user exists & status for each assignment (if UserId present)
                        if (assignment.UserId.HasValue)
                        {
                            if (!userDetails.ContainsKey(assignment.UserId.Value))
                            {
                                _logger.LogWarning(
                                    "BulkAssignRuleAsync: invalid user id {UserId} - skipping assignment",
                                    assignment.UserId);

                                response.Results.Add(new BulkAssignmentResult
                                {
                                    UserId = assignment.UserId,
                                    DesignationId = assignment.DesignationId,
                                    DepartmentId = assignment.DepartmentId,
                                    EmployeeName = "Unknown User",
                                    DesignationName = null,
                                    DepartmentName = null,
                                    IsSuccessful = false,
                                    Status = "Failed",
                                    ErrorMessage = "Invalid UserId: user not found"
                                });

                                failed++;
                                continue;
                            }

                            // Optional: re-verify status (defensive)
                            var userResult = await _userClient
                                .GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{assignment.UserId.Value}");

                            if (userResult?.Success == true && userResult.Data != null &&
                                userResult.Data.Status != UserStatus.Active)
                            {
                                var userDetail = userDetails[assignment.UserId.Value];

                                _logger.LogWarning(
                                    "BulkAssignRuleAsync: user {UserId} has status {Status} - skipping assignment",
                                    assignment.UserId, userResult.Data.Status);

                                response.Results.Add(new BulkAssignmentResult
                                {
                                    UserId = assignment.UserId,
                                    DesignationId = assignment.DesignationId,
                                    DepartmentId = assignment.DepartmentId,
                                    EmployeeName = userDetail.FullName,
                                    DesignationName = userDetail.Designation,
                                    DepartmentName = userDetail.Department,
                                    IsSuccessful = false,
                                    Status = "Failed",
                                    ErrorMessage =
                                        $"User is not Active. Only Active users can be assigned. Current status: {userResult.Data.Status}"
                                });

                                failed++;
                                continue;
                            }
                        }

                        // ===============================
                        // ⚙ UPSERT / REPLACE LOGIC HERE
                        // ===============================

                        // All existing assignments for this *target* (user OR designation)
                        var existingForTarget = existingAssignments
                            .Where(ea =>
                                // user-specific assignment target
                                (assignment.UserId.HasValue &&
                                 ea.UserId.HasValue &&
                                 ea.UserId == assignment.UserId) ||

                                // designation-based target (no user)
                                (!assignment.UserId.HasValue &&
                                 ea.UserId == null &&
                                 assignment.DesignationId.HasValue &&
                                 ea.DesignationId == assignment.DesignationId))
                            .ToList();

                        // Check if same rule is already assigned to this target
                        var existingSameRule = existingForTarget
                            .FirstOrDefault(ea => ea.AttendanceRuleId == request.AttendanceRuleId);

                        // Helper to get display info
                        (string FullName, string? Designation, string? Department) GetDetail()
                        {
                            if (assignment.UserId.HasValue && userDetails.ContainsKey(assignment.UserId.Value))
                                return userDetails[assignment.UserId.Value];

                            return ("Unknown User", null, null);
                        }

                        var detail = GetDetail();

                        if (existingSameRule != null)
                        {
                            // UPSERT: same rule, maybe update EffectiveDate
                            if (existingSameRule.EffectiveDate != request.EffectiveDate)
                            {
                                _logger.LogDebug(
                                    "Updating EffectiveDate for existing attendance assignment. AttendanceRuleId: {AttendanceRuleId}, UserId: {UserId}, DesignationId: {DesignationId}, OldDate: {OldDate}, NewDate: {NewDate}",
                                    request.AttendanceRuleId,
                                    assignment.UserId,
                                    assignment.DesignationId,
                                    existingSameRule.EffectiveDate,
                                    request.EffectiveDate);

                                existingSameRule.EffectiveDate = request.EffectiveDate;
                                existingSameRule.AdminId = request.AdminId;

                                response.Results.Add(new BulkAssignmentResult
                                {
                                    UserId = assignment.UserId,
                                    DesignationId = assignment.DesignationId,
                                    DepartmentId = assignment.DepartmentId,
                                    EmployeeName = detail.FullName,
                                    DesignationName = detail.Designation,
                                    DepartmentName = detail.Department,
                                    IsSuccessful = true,
                                    Status = "Updated",
                                    ErrorMessage = "EffectiveDate updated for existing assignment"
                                });

                                successful++;
                                await _context.SaveChangesAsync();
                            }
                            else
                            {
                                // No-op: same rule & same date
                                _logger.LogDebug(
                                    "Attendance rule and EffectiveDate unchanged. Skipping. AttendanceRuleId: {AttendanceRuleId}, UserId: {UserId}, DesignationId: {DesignationId}, EffectiveDate: {EffectiveDate}",
                                    request.AttendanceRuleId,
                                    assignment.UserId,
                                    assignment.DesignationId,
                                    request.EffectiveDate);

                                response.Results.Add(new BulkAssignmentResult
                                {
                                    UserId = assignment.UserId,
                                    DesignationId = assignment.DesignationId,
                                    DepartmentId = assignment.DepartmentId,
                                    EmployeeName = detail.FullName,
                                    DesignationName = detail.Designation,
                                    DepartmentName = detail.Department,
                                    IsSuccessful = true,
                                    Status = "Skipped",
                                    ErrorMessage = "No change (same rule and EffectiveDate)"
                                });

                                skipped++;
                            }

                            // Done for this assignment
                            continue;
                        }

                        // ❗ Different rule(s) already exist for this target → REPLACE them
                        if (existingForTarget.Any())
                        {
                            _logger.LogDebug(
                                "Replacing existing attendance assignments for target. AttendanceRuleId: {AttendanceRuleId}, UserId: {UserId}, DesignationId: {DesignationId}, ExistingCount: {ExistingCount}, OldRuleIds: {OldRuleIds}",
                                request.AttendanceRuleId,
                                assignment.UserId,
                                assignment.DesignationId,
                                existingForTarget.Count,
                                string.Join(",", existingForTarget.Select(e => e.AttendanceRuleId)));

                            _context.AssignAttendanceRules.RemoveRange(existingForTarget);

                            // keep in-memory list in sync
                            foreach (var ea in existingForTarget)
                            {
                                existingAssignments.Remove(ea);
                            }

                            await _context.SaveChangesAsync();
                        }

                        // Create NEW assignment (single rule per target)
                        var newAssignment = new AssignAttendanceRule
                        {
                            UserId = assignment.UserId,
                            DesignationId = assignment.DesignationId ?? 0,
                            AttendanceRuleId = request.AttendanceRuleId,
                            EffectiveDate = request.EffectiveDate,
                            AdminId = request.AdminId,
                            SchoolId = request.SchoolId
                        };

                        _context.AssignAttendanceRules.Add(newAssignment);
                        await _context.SaveChangesAsync();

                        // add to in-memory list so later iterations see it
                        existingAssignments.Add(newAssignment);

                        _logger.LogDebug(
                            "Successfully assigned rule to {EmployeeName} (userId={UserId}) with assignment ID {AssignmentId}",
                            detail.FullName, assignment.UserId, newAssignment.Id);

                        response.Results.Add(new BulkAssignmentResult
                        {
                            UserId = assignment.UserId,
                            DesignationId = assignment.DesignationId,
                            DepartmentId = assignment.DepartmentId,
                            EmployeeName = detail.FullName,
                            DesignationName = detail.Designation,
                            DepartmentName = detail.Department,
                            IsSuccessful = true,
                            Status = existingForTarget.Any() ? "Replaced" : "Assigned",
                            AssignmentId = newAssignment.Id
                        });

                        successful++;
                    }
                    catch (Exception ex)
                    {
                        var failedDetail =
                            (assignment.UserId.HasValue && userDetails.ContainsKey(assignment.UserId.Value))
                                ? userDetails[assignment.UserId.Value]
                                : ("Unknown User", null, null);

                        _logger.LogWarning(ex,
                            "Failed to assign rule to {EmployeeName} (userId={UserId})",
                            failedDetail.FullName, assignment.UserId);

                        response.Results.Add(new BulkAssignmentResult
                        {
                            UserId = assignment.UserId,
                            DesignationId = assignment.DesignationId,
                            DepartmentId = assignment.DepartmentId,
                            EmployeeName = failedDetail.FullName,
                            DesignationName = failedDetail.Designation,
                            DepartmentName = failedDetail.Department,
                            IsSuccessful = false,
                            Status = "Failed",
                            ErrorMessage = ex.Message
                        });

                        failed++;
                    }
                }

                response.SuccessfullyAssigned = successful;
                response.Failed = failed;
                response.Skipped = skipped;
                response.Message =
                    $"Bulk assignment completed: {successful} assigned/updated/replaced, {skipped} skipped, {failed} failed";

                _logger.LogInformation(
                    "Bulk assignment completed for attendance rule {AttendanceRuleId}, SchoolId {SchoolId}: {Successful} assigned/updated/replaced, {Skipped} skipped, {Failed} failed",
                    request.AttendanceRuleId, request.SchoolId, successful, skipped, failed);

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error during bulk assignment of attendance rule {AttendanceRuleId} for SchoolId {SchoolId}",
                    request?.AttendanceRuleId, request?.SchoolId);

                response.Message = $"Bulk assignment failed: {ex.Message}";
                response.Failed = response.TotalRequested;
                return response;
            }
        }



        public async Task<BulkRemoveAssignmentResponseDto> BulkRemoveAssignmentAsync(BulkRemoveAssignmentRequestDto request)
        {
            _logger.LogInformation("Starting bulk removal of {TotalRequested} attendance rule assignments for SchoolId: {SchoolId}, AdminId: {AdminId}", 
                request.AssignmentIds.Count, request.SchoolId, request.AdminId);

            var response = new BulkRemoveAssignmentResponseDto
            {
                TotalRequested = request.AssignmentIds.Count,
                ProcessedAt = DateTime.UtcNow
            };

            try
            {
                // 🔥 NEW: Validate required fields
                if (request.SchoolId <= 0)
                {
                    _logger.LogWarning("Invalid SchoolId for bulk removal");
                    response.Message = "schoolId is required and must be greater than 0";
                    response.Failed = response.TotalRequested;
                    return response;
                }

                if (request.AdminId == Guid.Empty)
                {
                    _logger.LogWarning("Invalid AdminId for bulk removal");
                    response.Message = "adminId is required";
                    response.Failed = response.TotalRequested;
                    return response;
                }

                // 🔥 NEW: Validate admin permissions
                var adminCheck = await AssertHrmsAdminAsync(request.AdminId, request.SchoolId, CancellationToken.None);
                if (!adminCheck.Ok)
                {
                    _logger.LogWarning("Admin validation failed for bulk removal: {Message}", adminCheck.Message);
                    response.Message = adminCheck.Message;
                    response.Failed = response.TotalRequested;
                    return response;
                }

                var assignments = await _context.AssignAttendanceRules
                    .Include(a => a.AttendanceRule)
                    .Where(a => request.AssignmentIds.Contains(a.Id))
                    .ToListAsync();

                if (!assignments.Any())
                {
                    _logger.LogWarning("No valid assignment records found for bulk removal");
                    response.Message = "No valid assignment records found";
                    return response;
                }

                // 🔥 NEW: Validate all assignments belong to the same school
                var invalidSchoolAssignments = assignments.Where(a => a.SchoolId != request.SchoolId).ToList();
                if (invalidSchoolAssignments.Any())
                {
                    _logger.LogWarning("Found {Count} assignments that don't belong to SchoolId {SchoolId}", 
                        invalidSchoolAssignments.Count, request.SchoolId);
                    response.Message = $"Some assignments do not belong to the specified school. Invalid assignments: {invalidSchoolAssignments.Count}";
                    response.Failed = response.TotalRequested;
                    return response;
                }

                _logger.LogDebug("Found {AssignmentCount} assignments to remove for SchoolId {SchoolId}", 
                    assignments.Count, request.SchoolId);

                // Get user details for reporting
                var userIds = assignments.Where(a => a.UserId.HasValue).Select(a => a.UserId.Value).ToList();
                var userDetails = await GetUserDetailsBatch(userIds);
                _logger.LogDebug("Retrieved details for {UserDetailCount} users for removal reporting", userDetails.Count);

                var successful = 0;
                var failed = 0;

                foreach (var assignment in assignments)
                {
                    try
                    {
                        _logger.LogDebug("Removing assignment {AssignmentId} for attendance rule {AttendanceRuleId}", 
                            assignment.Id, assignment.AttendanceRuleId);

                        _context.AssignAttendanceRules.Remove(assignment);
                        await _context.SaveChangesAsync();

                        var employeeName = assignment.UserId.HasValue && userDetails.ContainsKey(assignment.UserId.Value)
                            ? userDetails[assignment.UserId.Value].FullName
                            : "Unknown User";

                        response.Results.Add(new BulkRemovalResult
                        {
                            AssignmentId = assignment.Id,
                            UserId = assignment.UserId,
                            EmployeeName = employeeName,
                            IsSuccessful = true
                        });

                        successful++;
                    }
                    catch (Exception ex)
                    {
                        var employeeName = assignment.UserId.HasValue && userDetails.ContainsKey(assignment.UserId.Value)
                            ? userDetails[assignment.UserId.Value].FullName
                            : "Unknown User";

                        _logger.LogWarning(ex, "Failed to remove assignment {AssignmentId} for {EmployeeName}", 
                            assignment.Id, employeeName);

                        response.Results.Add(new BulkRemovalResult
                        {
                            AssignmentId = assignment.Id,
                            UserId = assignment.UserId,
                            EmployeeName = employeeName,
                            IsSuccessful = false,
                            ErrorMessage = ex.Message
                        });

                        failed++;
                    }
                }

                response.SuccessfullyRemoved = successful;
                response.Failed = failed;
                response.Message = $"Bulk removal completed: {successful} removed, {failed} failed";

                _logger.LogInformation("Bulk removal completed for SchoolId {SchoolId}: {Successful} removed, {Failed} failed", 
                    request.SchoolId, successful, failed);

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during bulk removal of attendance rule assignments for SchoolId {SchoolId}", 
                    request.SchoolId);
                response.Message = $"Bulk removal failed: {ex.Message}";
                response.Failed = response.TotalRequested;
                return response;
            }
        }

        public async Task<List<AssignAttendanceRule>> GetExistingAssignmentsAsync(List<Guid> userIds, List<int> designationIds)
        {
            _logger.LogDebug("Checking for existing assignments for {UserCount} users and {DesignationCount} designations", 
                userIds.Count, designationIds.Count);

            try
            {
                var existingAssignments = await _context.AssignAttendanceRules
                    .Where(a =>
                // Only get user-specific assignments (where UserId is set)
                (userIds.Any() && a.UserId.HasValue && userIds.Contains(a.UserId.Value)) ||
                // Only get designation-based assignments (where UserId is NOT set)
                (designationIds.Any() && !a.UserId.HasValue && designationIds.Contains(a.DesignationId)))
                    .ToListAsync();

                _logger.LogDebug("Found {ExistingCount} existing assignments", existingAssignments.Count);
                return existingAssignments;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving existing assignments");
                throw;
            }
        }

        // Helper method to get user details
        private async Task<Dictionary<Guid, (string FullName, string? Designation, String? Department)>> GetUserDetailsBatch(List<Guid> userIds)
        {
            _logger.LogDebug("Fetching user details for {UserCount} users", userIds.Count);

            var userDetails = new Dictionary<Guid, (string FullName, string? Designation, String? Department)>();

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
                                BuildFullName(userResult.Data),
                                userResult.Data.DesignationName,
                                userResult.Data.DepartmentName
                            );
                            _logger.LogDebug("Successfully fetched details for user {UserId}: {UserName}", 
                                userId, userDetails[userId].FullName);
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
                // Return empty dictionary if user fetch fails
            }

            return userDetails;
        }

        private string BuildFullName(UserResponse u)
        {
            return string.Join(" ",
                new[] { u.FirstName, u.MiddleName, u.LastName }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
        }

        // Add this method to implement the missing interface member
        public async Task<bool> ValidateUserExistsAsync(Guid userId)
        {
            try
            {
                var userResult = await _userClient.GetAsync<Result<UserResponse>>(
                    $"{ApiConstants.GetUserDetails}/{userId}"
                );
                return userResult?.Success == true && userResult.Data != null && userResult.Data.Id.HasValue;
            }
            catch
            {
                return false;
            }
        }

        public async Task<Result<int>> CreateAsync(AttendanceRuleRequestDto dto, CancellationToken ct = default)
        {
            try
            {
                // Validate required fields
                if (dto.SchoolId <= 0)
                    return CreateValidationErrorResult<int>("schoolId is required.", "schoolId is required.");

                if (dto.AdminId == Guid.Empty)
                    return CreateValidationErrorResult<int>("adminId is required.", "adminId is required.");

                // Validate admin permissions
                var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId, ct);
                if (!adminCheck.Ok)
                    return CreateValidationErrorResult<int>(adminCheck.Message, adminCheck.Message);

                _logger.LogInformation("Creating attendance rule for SchoolId: {SchoolId}, AdminId: {AdminId}", 
                    dto.SchoolId, dto.AdminId);

                var entity = new AttendanceRule
                {
                    SchoolId = dto.SchoolId,
                    AdminId = dto.AdminId,
                    RuleName = dto.RuleName,
                    // Map other properties
                };

                _context.Set<AttendanceRule>().Add(entity);
                await _context.SaveChangesAsync(ct);

                _logger.LogInformation("Attendance rule created successfully. Id: {Id}, SchoolId: {SchoolId}", 
                    entity.Id, dto.SchoolId);

                return CreateSuccessResult(entity.Id, "Attendance rule created successfully", "201");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating attendance rule for SchoolId: {SchoolId}", dto.SchoolId);
                return CreateErrorResult<int>("Failed to create attendance rule", ex.Message);
            }
        }

        public async Task<Result<bool>> UpdateAsync(int id, UpdateAttendanceRuleDto dto, CancellationToken ct = default)
        {
            try
            {
                // Validate required fields
                if (dto.SchoolId <= 0)
                    return CreateValidationErrorResult<bool>("schoolId is required.", "schoolId is required.");

                if (dto.AdminId == Guid.Empty)
                    return CreateValidationErrorResult<bool>("adminId is required.", "adminId is required.");

                // Validate admin permissions
                var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId, ct);
                if (!adminCheck.Ok)
                    return CreateValidationErrorResult<bool>(adminCheck.Message, adminCheck.Message);

                var entity = await _context.Set<AttendanceRule>()
                    .FirstOrDefaultAsync(x => x.Id == id, ct);

                if (entity is null)
                {
                    _logger.LogWarning("Attendance rule not found for update. Id: {Id}", id);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Attendance rule not found",
                        StatusCode = "404"
                    };
                }

                // Verify school ownership
                if (entity.SchoolId != dto.SchoolId)
                {
                    _logger.LogWarning("SchoolId mismatch. Id: {Id}, EntitySchoolId: {EntitySchoolId}, RequestSchoolId: {SchoolId}",
                        id, entity.SchoolId, dto.SchoolId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Mismatched schoolId for this attendance rule.",
                        StatusCode = "403"
                    };
                }

                // Track changes
                var originalRuleName = entity.RuleName;

                entity.AdminId = dto.AdminId;
                entity.RuleName = dto.RuleName;
                // Update other properties

                await _context.SaveChangesAsync(ct);

                _logger.LogInformation("Attendance rule updated successfully. Id: {Id}, SchoolId: {SchoolId}", 
                    id, dto.SchoolId);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Attendance rule updated successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating attendance rule with Id: {Id}", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to update attendance rule",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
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

                var adminRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "it_head",
                        "hrms_admin",
                        "super_admin"
                    };

                var isAdmin = res.Data.Roles?.Any(r => adminRoles.Contains(r?.Trim() ?? "")) ?? false;
                if (!isAdmin)
                    return (false, "Only hrms_admin, it_head and super_admin can manage attendance rules.");

                return (true, "OK");
            }
            catch (Exception)
            {
                return (false, "Failed to validate admin with SMS.");
            }
        }

        private Result<T> CreateValidationErrorResult<T>(string message, string errorMessage)
        {
            return new Result<T>
            {
                Success = false,
                Data = default,
                Message = message,
                StatusCode = "400",
                Errors = new List<Errors>
                {
                    new Errors { ErrorMessage = errorMessage }
                }
            };
        }

        private Result<T> CreateSuccessResult<T>(T data, string message, string statusCode = "200")
        {
            return new Result<T>
            {
                Success = true,
                Data = data,
                Message = message,
                StatusCode = statusCode
            };
        }

        private Result<T> CreateErrorResult<T>(string message, string errorMessage, string statusCode = "500")
        {
            return new Result<T>
            {
                Success = false,
                Data = default,
                Message = message,
                StatusCode = statusCode,
                Errors = new List<Errors>
                {
                    new Errors { ErrorMessage = errorMessage }
                }
            };
        }
    }
}
