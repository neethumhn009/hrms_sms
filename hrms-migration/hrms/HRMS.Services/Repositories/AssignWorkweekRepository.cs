using HRMS.Entity.DTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace HRMS.Services.Repositories
{
    public class AssignWorkWeekRepository : IAssignWorkWeekRepository
    {
        private readonly ApplicationDbContext _db;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<AssignWorkWeekRepository> _logger;

        // Add constants for date validation
        private static readonly int MaxFutureDays = 365; // 1 year into future
        private static readonly int MaxPastDays = 30;    // 30 days into past

        public AssignWorkWeekRepository(ApplicationDbContext db, IGenericUserClientRepository userClient, ILogger<AssignWorkWeekRepository> logger)
        {
            _db = db;
            _userClient = userClient ?? throw new ArgumentNullException(nameof(userClient));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        private static Result<DateTime> ValidateEffectiveDate(DateTime effectiveFrom)
        {
            var today = DateTime.UtcNow.Date;

            if (effectiveFrom.Date > today.AddDays(MaxFutureDays))
            {
                return new Result<DateTime>
                {
                    Success = false,
                    Message = $"Effective date cannot be more than {MaxFutureDays} days in the future.",
                    StatusCode = "400"
                };
            }

            if (effectiveFrom.Date < today.AddDays(-MaxPastDays))
            {
                return new Result<DateTime>
                {
                    Success = false,
                    Message = $"Effective date cannot be more than {MaxPastDays} days in the past.",
                    StatusCode = "400"
                };
            }

            return new Result<DateTime>
            {
                Success = true,
                Data = effectiveFrom,
                Message = "Effective date is valid",
                StatusCode = "200"
            };
        }

        // in AssignWorkWeekRepository

        private async Task<Result<Guid>> ValidateAdminAsync(Guid? adminId, CancellationToken ct = default)
        {
            _logger.LogDebug("Validating admin user. AdminId: {AdminId}", adminId);

            if (!adminId.HasValue || adminId == Guid.Empty)
            {
                _logger.LogDebug("Invalid adminId format (null or empty GUID). AdminId: {AdminId}", adminId);
                return new Result<Guid>
                {
                    Success = false,
                    Message = "Invalid adminId format.",
                    StatusCode = "400"
                };
            }

            try
            {
                // Call the common validator which allows it_head, hrms_admin, super_admin
                var actionResult = await HRMS.Services.Common.AdminValidation
                    .ValidateAdminAsync(_userClient, adminId.Value);

                if (actionResult is null)
                {
                    // Authorized
                    _logger.LogDebug("Admin validation successful. AdminId: {AdminId}", adminId);
                    return new Result<Guid>
                    {
                        Success = true,
                        Data = adminId.Value,
                        Message = "Admin validation successful",
                        StatusCode = "200"
                    };
                }

                // Not authorized or not found etc.  Extract message & code from payload we constructed there
                if (actionResult is BadRequestObjectResult badReq && badReq.Value is not null)
                {
                    // value was created as an anonymous object with Message and ErrorCode
                    var payload = System.Text.Json.JsonSerializer.Serialize(badReq.Value);
                    var doc = System.Text.Json.JsonDocument.Parse(payload).RootElement;

                    string message = doc.TryGetProperty("Message", out var m) ? m.GetString() ?? "Invalid admin" : "Invalid admin";
                    string errorCode = doc.TryGetProperty("ErrorCode", out var e) ? e.GetString() ?? "BAD_REQUEST" : "BAD_REQUEST";

                    // Map to sensible StatusCode based on the error code
                    var status = errorCode switch
                    {
                        "ADMIN_ID_MALFORMED" => "400",
                        "ADMIN_NOT_FOUND" => "400",
                        "ADMIN_ROLE_UNAUTHORIZED" => "403",
                        _ => "400"
                    };

                    _logger.LogWarning("Admin validation failed. AdminId: {AdminId}, ErrorCode: {ErrorCode}, Message: {Message}",
                        adminId, errorCode, message);

                    return new Result<Guid>
                    {
                        Success = false,
                        Message = message,
                        StatusCode = status
                    };
                }

                // Fallback if some other ActionResult comes back (shouldn't in current code)
                return new Result<Guid>
                {
                    Success = false,
                    Message = "Invalid adminId.",
                    StatusCode = "400"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating admin user. AdminId: {AdminId}", adminId);
                return new Result<Guid>
                {
                    Success = false,
                    Message = $"Error validating admin: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        private async Task<Result<List<Guid>>> ValidateUsersForAssignment(int workWeekRuleId, List<Guid> userIds, CancellationToken ct = default)
        {
            _logger.LogDebug("Validating users for assignment. WorkWeekRuleId: {WorkWeekRuleId}, UserCount: {UserCount}",
                workWeekRuleId, userIds.Count);

            var errors = new List<string>();

            foreach (var userId in userIds)
            {
                var existsResult = await IsAssignmentExistsAsync(workWeekRuleId, userId, ct);
                if (!existsResult.Success)
                {
                    _logger.LogWarning("Error checking assignment for user. WorkWeekRuleId: {WorkWeekRuleId}, UserId: {UserId}, Error: {Error}",
                        workWeekRuleId, userId, existsResult.Message);
                    errors.Add($"Error checking assignment for user {userId}: {existsResult.Message}");
                }
                else if (existsResult.Data)
                {
                    _logger.LogWarning("Assignment already exists. WorkWeekRuleId: {WorkWeekRuleId}, UserId: {UserId}",
                        workWeekRuleId, userId);
                    errors.Add($"Work week rule {workWeekRuleId} is already assigned to user {userId}.");
                }
            }

            if (errors.Any())
            {
                _logger.LogWarning("User validation failed. WorkWeekRuleId: {WorkWeekRuleId}, ErrorCount: {ErrorCount}",
                    workWeekRuleId, errors.Count);
                return new Result<List<Guid>>
                {
                    Success = false,
                    Message = $"Existing assignments found: {string.Join(", ", errors)}",
                    StatusCode = "400"
                };
            }

            _logger.LogDebug("User validation successful. WorkWeekRuleId: {WorkWeekRuleId}, ValidatedUserCount: {ValidatedUserCount}",
                workWeekRuleId, userIds.Count);
            return new Result<List<Guid>>
            {
                Success = true,
                Data = userIds,
                Message = "User validation successful",
                StatusCode = "200"
            };
        }
public async Task<Result<BulkAssignmentResultDto>> BulkAssignAsync(BulkAssignWorkWeekDto dto, CancellationToken ct = default)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting bulk assignment operation with upsert functionality. OperationId: {OperationId}, RuleId: {RuleId}, UserCount: {UserCount}, EffectiveFrom: {EffectiveFrom}, AdminId: {AdminId}",
                operationId, dto?.SelectedRuleId, dto?.SelectedUserIds?.Count, dto?.EffectiveFrom, dto?.AdminId);

            try
            {
                if (dto is null)
                {
                    _logger.LogWarning("Bulk assign failed - null DTO. OperationId: {OperationId}", operationId);
                    return new Result<BulkAssignmentResultDto>
                    {
                        Success = false,
                        Message = "Assignment data cannot be null.",
                        StatusCode = "400"
                    };
                }

                if (dto.SelectedUserIds is null || dto.SelectedUserIds.Count == 0)
                {
                    _logger.LogWarning("Bulk assign failed - no users selected. OperationId: {OperationId}", operationId);
                    return new Result<BulkAssignmentResultDto>
                    {
                        Success = false,
                        Message = "At least one user must be selected.",
                        StatusCode = "400"
                    };
                }

                // Validate admin
                _logger.LogDebug("Validating admin for bulk assignment. OperationId: {OperationId}, AdminId: {AdminId}",
                    operationId, dto.AdminId);
                var adminValidation = await ValidateAdminAsync(dto.AdminId, ct);
                if (!adminValidation.Success)
                {
                    _logger.LogWarning("Admin validation failed in bulk assignment. OperationId: {OperationId}, AdminId: {AdminId}, Error: {Error}",
                        operationId, dto.AdminId, adminValidation.Message);
                    return new Result<BulkAssignmentResultDto>
                    {
                        Success = false,
                        Message = adminValidation.Message,
                        StatusCode = adminValidation.StatusCode
                    };
                }

                // Validate effective date
                _logger.LogDebug("Validating effective date for bulk assignment. OperationId: {OperationId}, EffectiveFrom: {EffectiveFrom}",
                    operationId, dto.EffectiveFrom);
                var dateValidation = ValidateEffectiveDate(dto.EffectiveFrom);
                if (!dateValidation.Success)
                {
                    _logger.LogWarning("Effective date validation failed in bulk assignment. OperationId: {OperationId}, EffectiveFrom: {EffectiveFrom}, Error: {Error}",
                        operationId, dto.EffectiveFrom, dateValidation.Message);
                    return new Result<BulkAssignmentResultDto>
                    {
                        Success = false,
                        Message = dateValidation.Message,
                        StatusCode = dateValidation.StatusCode
                    };
                }

                var errors = new List<string>();
                var created = 0;
                var updated = 0;
                var replaced = 0;

                // tracking & info notes
                var skipped = 0;
                var notes = new List<string>();

                _logger.LogDebug("Starting transaction for bulk assignment with upsert. OperationId: {OperationId}", operationId);
                using var transaction = await _db.Database.BeginTransactionAsync(ct);
                try
                {
                    foreach (var userId in dto.SelectedUserIds.Distinct())
                    {
                        try
                        {
                            // Pull all existing assignments for this user
                            var existingAssignments = await _db.AssignWorkWeeks
                                .Where(a => a.UserId == userId)
                                .ToListAsync(ct);

                            // Existing assignment for the SAME rule?
                            var existingForSameRule = existingAssignments
                                .FirstOrDefault(a => a.WorkWeekRuleId == dto.SelectedRuleId);

                            if (existingForSameRule != null)
                            {
                                // UPSERT (update) path: same rule already assigned
                                if (existingForSameRule.EffectiveFrom != dto.EffectiveFrom)
                                {
                                    _logger.LogDebug("Updating EffectiveFrom for existing assignment. OperationId: {OperationId}, UserId: {UserId}, RuleId: {RuleId}, OldDate: {OldDate}, NewDate: {NewDate}",
                                        operationId, userId, dto.SelectedRuleId, existingForSameRule.EffectiveFrom, dto.EffectiveFrom);

                                    existingForSameRule.EffectiveFrom = dto.EffectiveFrom;
                                    existingForSameRule.AdminId = dto.AdminId;
                                    //existingForSameRule.UpdatedAt = DateTime.UtcNow; // if you have this column

                                    updated++;
                                    notes.Add($"User {userId}: Updated EffectiveFrom for rule {dto.SelectedRuleId}.");
                                }
                                else
                                {
                                    // No-op: same rule and same date
                                    _logger.LogDebug("Rule and EffectiveFrom unchanged. Skipping. OperationId: {OperationId}, UserId: {UserId}, RuleId: {RuleId}, EffectiveFrom: {EffectiveFrom}",
                                        operationId, userId, dto.SelectedRuleId, dto.EffectiveFrom);

                                    notes.Add($"User {userId}: No change (same rule and EffectiveFrom).");
                                    skipped++;
                                }
                            }
                            else
                            {
                                // Rule changed: replace *all* existing assignments for this user, then add the new one
                                if (existingAssignments.Any())
                                {
                                    _logger.LogDebug("Replacing existing assignments for user. OperationId: {OperationId}, UserId: {UserId}, ExistingCount: {ExistingCount}, OldRuleIds: {OldRuleIds}",
                                        operationId, userId, existingAssignments.Count, string.Join(",", existingAssignments.Select(a => a.WorkWeekRuleId)));

                                    _db.AssignWorkWeeks.RemoveRange(existingAssignments);
                                    replaced++;
                                    notes.Add($"User {userId}: Replaced {existingAssignments.Count} existing assignment(s).");
                                }

                                var assignment = new AssignWorkWeek
                                {
                                    WorkWeekRuleId = dto.SelectedRuleId,
                                    UserId = userId,
                                    AdminId = dto.AdminId,
                                    EffectiveFrom = dto.EffectiveFrom,
                                    CreatedAt = DateTime.UtcNow
                                };

                                await _db.AssignWorkWeeks.AddAsync(assignment, ct);
                                created++;

                                _logger.LogDebug("Assignment created. OperationId: {OperationId}, UserId: {UserId}, RuleId: {RuleId}, EffectiveFrom: {EffectiveFrom}",
                                    operationId, userId, dto.SelectedRuleId, dto.EffectiveFrom);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error creating/updating assignment for user in bulk operation. OperationId: {OperationId}, UserId: {UserId}",
                                operationId, userId);
                            errors.Add($"User {userId}: {ex.Message}");
                        }
                    }

                    await _db.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);

                    _logger.LogInformation("Bulk assignment upsert committed. OperationId: {OperationId}, Created: {Created}, Updated: {Updated}, Replaced: {Replaced}, Skipped: {Skipped}, Errors: {ErrorCount}",
                        operationId, created, updated, replaced, skipped, errors.Count);

                    var successMessage =
                        $"Successfully processed {dto.SelectedUserIds.Count} employees. " +
                        $"Created: {created}, Updated: {updated}, Replaced: {replaced}, Skipped: {skipped}.";

                    var result = new BulkAssignmentResultDto(
                        dto.SelectedUserIds.Count,
                        created + updated + replaced,     // total successful ops
                        skipped,
                        errors.Concat(notes).ToList(),
                        successMessage
                    );

                    return new Result<BulkAssignmentResultDto>
                    {
                        Success = true,
                        Data = result,
                        Message = "Bulk assignment upsert completed successfully",
                        StatusCode = "200"
                    };
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync(ct);
                    _logger.LogError(ex, "Database error during bulk assignment upsert; transaction rolled back. OperationId: {OperationId}", operationId);
                    return new Result<BulkAssignmentResultDto>
                    {
                        Success = false,
                        Message = $"Database error during bulk assignment: {ex.Message}",
                        StatusCode = "500"
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during bulk assignment upsert. OperationId: {OperationId}", operationId);
                return new Result<BulkAssignmentResultDto>
                {
                    Success = false,
                    Message = $"Error during bulk assignment: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        

        public async Task<Result<IReadOnlyList<AssignWorkWeek>>> AssignToUsersAsync(AssignWorkWeekToUsersDto dto, CancellationToken ct = default)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting assign to users operation with upsert functionality. OperationId: {OperationId}, WorkWeekRuleId: {WorkWeekRuleId}, UserCount: {UserCount}, EffectiveFrom: {EffectiveFrom}, AdminId: {AdminId}",
                operationId, dto?.WorkWeekRuleId, dto?.UserIds?.Count, dto?.EffectiveFrom, dto?.AdminId);

            try
            {
                if (dto is null)
                {
                    _logger.LogWarning("Assign to users failed - null DTO. OperationId: {OperationId}", operationId);
                    return new Result<IReadOnlyList<AssignWorkWeek>>
                    {
                        Success = false,
                        Message = "Assignment data cannot be null.",
                        StatusCode = "400"
                    };
                }

                if (dto.UserIds is null || dto.UserIds.Count == 0)
                {
                    _logger.LogWarning("Assign to users failed - no users specified. OperationId: {OperationId}", operationId);
                    return new Result<IReadOnlyList<AssignWorkWeek>>
                    {
                        Success = false,
                        Message = "At least one user must be specified.",
                        StatusCode = "400"
                    };
                }

                // Validate admin
                var adminValidation = await ValidateAdminAsync(dto.AdminId, ct);
                if (!adminValidation.Success)
                {
                    _logger.LogWarning("Admin validation failed in assign to users. OperationId: {OperationId}, AdminId: {AdminId}, Error: {Error}",
                        operationId, dto.AdminId, adminValidation.Message);
                    return new Result<IReadOnlyList<AssignWorkWeek>>
                    {
                        Success = false,
                        Message = adminValidation.Message,
                        StatusCode = adminValidation.StatusCode
                    };
                }

                // Validate effective date
                var dateValidation = ValidateEffectiveDate(dto.EffectiveFrom);
                if (!dateValidation.Success)
                {
                    _logger.LogWarning("Effective date validation failed in assign to users. OperationId: {OperationId}, EffectiveFrom: {EffectiveFrom}, Error: {Error}",
                        operationId, dto.EffectiveFrom, dateValidation.Message);
                    return new Result<IReadOnlyList<AssignWorkWeek>>
                    {
                        Success = false,
                        Message = dateValidation.Message,
                        StatusCode = dateValidation.StatusCode
                    };
                }

                var resultAssignments = new List<AssignWorkWeek>();
                var messages = new List<string>();
                var created = 0;
                var updated = 0;
                var skipped = 0; // NEW

                _logger.LogDebug("Starting transaction for assign to users with upsert. OperationId: {OperationId}", operationId);
                using var transaction = await _db.Database.BeginTransactionAsync(ct);
                try
                {
                    foreach (var userId in dto.UserIds.Distinct())
                    {
                        try
                        {
                            // Get all existing assignments for this user
                            var existingAssignments = await _db.AssignWorkWeeks
                                .Include(a => a.WorkWeekRule)
                                .Where(a => a.UserId == userId)
                                .ToListAsync(ct);

                            // Check if user already has the same rule assigned
                            var existingForSameRule = existingAssignments.FirstOrDefault(a => a.WorkWeekRuleId == dto.WorkWeekRuleId);

                            if (existingForSameRule != null)
                            {
                                // NEW: Skip re-assigning the same rule
                                messages.Add($"User {userId}: Work week rule {dto.WorkWeekRuleId} is already assigned.");
                                _logger.LogDebug("Rule already assigned (single assign). Skipping. OperationId: {OperationId}, UserId: {UserId}, RuleId: {RuleId}",
                                    operationId, userId, dto.WorkWeekRuleId);
                                skipped++;
                                continue;
                            }
                            else
                            {
                                // Remove all existing assignments for this user (replace with new rule)
                                if (existingAssignments.Any())
                                {
                                    _logger.LogDebug("Replacing existing assignments for user. OperationId: {OperationId}, UserId: {UserId}, ExistingCount: {ExistingCount}, OldRuleIds: {OldRuleIds}",
                                        operationId, userId, existingAssignments.Count, string.Join(",", existingAssignments.Select(a => a.WorkWeekRuleId)));

                                    _db.AssignWorkWeeks.RemoveRange(existingAssignments);
                                    messages.Add($"User {userId}: Replaced {existingAssignments.Count} existing assignment(s) with new rule {dto.WorkWeekRuleId}.");
                                }
                                else
                                {
                                    messages.Add($"User {userId}: Created new rule assignment.");
                                }

                                // Create new assignment
                                var newAssignment = new AssignWorkWeek
                                {
                                    WorkWeekRuleId = dto.WorkWeekRuleId,
                                    UserId = userId,
                                    AdminId = dto.AdminId,
                                    EffectiveFrom = dto.EffectiveFrom,
                                    CreatedAt = DateTime.UtcNow
                                };

                                await _db.AssignWorkWeeks.AddAsync(newAssignment, ct);
                                resultAssignments.Add(newAssignment);
                                created++;

                                _logger.LogDebug("Created new assignment replacing existing ones. OperationId: {OperationId}, UserId: {UserId}, NewRuleId: {NewRuleId}",
                                    operationId, userId, dto.WorkWeekRuleId);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error processing user in assign to users with upsert. OperationId: {OperationId}, UserId: {UserId}",
                                operationId, userId);
                            throw; // Re-throw to rollback transaction
                        }
                    }

                    await _db.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);

                    // Load WorkWeekRule navigation properties for the result
                    foreach (var assignment in resultAssignments.Where(a => a.WorkWeekRule == null))
                    {
                        await _db.Entry(assignment)
                            .Reference(a => a.WorkWeekRule)
                            .LoadAsync(ct);
                    }

                    _logger.LogInformation("Assign to users with upsert completed successfully. OperationId: {OperationId}, Created: {Created}, Updated: {Updated}, Skipped: {Skipped}, TotalProcessed: {TotalProcessed}",
                        operationId, created, updated, skipped, resultAssignments.Count);

                    // CHANGED: include Skipped in the summary
                    var summaryMessage = $"Successfully processed {dto.UserIds.Count} users. " +
                                         $"Created: {created}, Updated: {updated}, Skipped (already assigned): {skipped}. " +
                                         $"All applicable users now have the assigned work week rule.";

                    return new Result<IReadOnlyList<AssignWorkWeek>>
                    {
                        Success = true,
                        Data = resultAssignments.AsReadOnly(),
                        Message = summaryMessage,
                        StatusCode = created > 0 ? "201" : "200" // 201 if any created, 200 if only updates/skips
                    };
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync(ct);
                    _logger.LogError(ex, "Database error during assign to users with upsert, transaction rolled back. OperationId: {OperationId}", operationId);
                    return new Result<IReadOnlyList<AssignWorkWeek>>
                    {
                        Success = false,
                        Message = $"Database error during assignment with replacement: {ex.Message}",
                        StatusCode = "500"
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during assign to users with upsert operation. OperationId: {OperationId}", operationId);
                return new Result<IReadOnlyList<AssignWorkWeek>>
                {
                    Success = false,
                    Message = $"Error during assignment with replacement: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<AssignWorkWeek>> UpdateAssignmentAsync(Guid userId, int currentRuleId, DateTime effectiveFrom, Guid? adminId, int? newWorkWeekRuleId = null, CancellationToken ct = default)
        {
            _logger.LogInformation("Updating assignment. UserId: {UserId}, CurrentRuleId: {CurrentRuleId}, EffectiveFrom: {EffectiveFrom}, AdminId: {AdminId}, NewWorkWeekRuleId: {NewWorkWeekRuleId}",
                userId, currentRuleId, effectiveFrom, adminId, newWorkWeekRuleId);

            try
            {
                // Validate admin
                var adminValidation = await ValidateAdminAsync(adminId, ct);
                if (!adminValidation.Success)
                {
                    _logger.LogWarning("Admin validation failed in update assignment. UserId: {UserId}, CurrentRuleId: {CurrentRuleId}, AdminId: {AdminId}, Error: {Error}",
                        userId, currentRuleId, adminId, adminValidation.Message);
                    return new Result<AssignWorkWeek>
                    {
                        Success = false,
                        Message = adminValidation.Message,
                        StatusCode = adminValidation.StatusCode
                    };
                }

                // Validate effective date
                var dateValidation = ValidateEffectiveDate(effectiveFrom);
                if (!dateValidation.Success)
                {
                    _logger.LogWarning("Effective date validation failed in update assignment. UserId: {UserId}, CurrentRuleId: {CurrentRuleId}, EffectiveFrom: {EffectiveFrom}, Error: {Error}",
                        userId, currentRuleId, effectiveFrom, dateValidation.Message);
                    return new Result<AssignWorkWeek>
                    {
                        Success = false,
                        Message = dateValidation.Message,
                        StatusCode = dateValidation.StatusCode
                    };
                }

                // If updating to a new rule, validate that the new rule assignment doesn't already exist
                if (newWorkWeekRuleId.HasValue && newWorkWeekRuleId.Value != currentRuleId)
                {
                    var existingNewRuleAssignment = await IsAssignmentExistsAsync(newWorkWeekRuleId.Value, userId, ct);
                    if (!existingNewRuleAssignment.Success)
                    {
                        _logger.LogWarning("Error checking new rule assignment existence. UserId: {UserId}, NewWorkWeekRuleId: {NewWorkWeekRuleId}, Error: {Error}",
                            userId, newWorkWeekRuleId, existingNewRuleAssignment.Message);
                        return new Result<AssignWorkWeek>
                        {
                            Success = false,
                            Message = $"Error validating new rule assignment: {existingNewRuleAssignment.Message}",
                            StatusCode = "500"
                        };
                    }

                    if (existingNewRuleAssignment.Data)
                    {
                        _logger.LogWarning("New rule already assigned to user. UserId: {UserId}, NewWorkWeekRuleId: {NewWorkWeekRuleId}",
                            userId, newWorkWeekRuleId);
                        return new Result<AssignWorkWeek>
                        {
                            Success = false,
                            Message = $"Work week rule {newWorkWeekRuleId} is already assigned to this user.",
                            StatusCode = "400"
                        };
                    }

                    // Validate that the new work week rule exists
                    var newRule = await _db.WorkWeeks.FindAsync(new object[] { newWorkWeekRuleId.Value }, ct);
                    if (newRule == null)
                    {
                        _logger.LogWarning("New work week rule not found. NewWorkWeekRuleId: {NewWorkWeekRuleId}", newWorkWeekRuleId);
                        return new Result<AssignWorkWeek>
                        {
                            Success = false,
                            Message = $"Work week rule with ID {newWorkWeekRuleId} not found.",
                            StatusCode = "404"
                        };
                    }
                }

                var assignment = await _db.AssignWorkWeeks
                    .Include(a => a.WorkWeekRule)
                    .FirstOrDefaultAsync(a => a.UserId == userId && a.WorkWeekRuleId == currentRuleId, ct);

                if (assignment == null)
                {
                    _logger.LogWarning("Assignment not found for update. UserId: {UserId}, CurrentRuleId: {CurrentRuleId}", userId, currentRuleId);
                    return new Result<AssignWorkWeek>
                    {
                        Success = false,
                        Message = "Assignment not found for this user and rule.",
                        StatusCode = "404"
                    };
                }

                _logger.LogDebug("Updating assignment details. AssignmentId: {AssignmentId}, OldEffectiveFrom: {OldEffectiveFrom}, NewEffectiveFrom: {NewEffectiveFrom}, OldAdminId: {OldAdminId}, NewAdminId: {NewAdminId}, OldRuleId: {OldRuleId}, NewRuleId: {NewRuleId}",
                    assignment.Id, assignment.EffectiveFrom, effectiveFrom, assignment.AdminId, adminId, assignment.WorkWeekRuleId, newWorkWeekRuleId ?? assignment.WorkWeekRuleId);

                // Update the assignment
                assignment.EffectiveFrom = effectiveFrom;
                assignment.AdminId = adminId;

                // Update the work week rule if a new one is provided
                if (newWorkWeekRuleId.HasValue && newWorkWeekRuleId.Value != currentRuleId)
                {
                    assignment.WorkWeekRuleId = newWorkWeekRuleId.Value;
                    _logger.LogDebug("Work week rule updated in assignment. AssignmentId: {AssignmentId}, OldRuleId: {OldRuleId}, NewRuleId: {NewRuleId}",
                        assignment.Id, currentRuleId, newWorkWeekRuleId);
                }

                await _db.SaveChangesAsync(ct);

                // Reload to get updated WorkWeekRule navigation property
                await _db.Entry(assignment).Reference(a => a.WorkWeekRule).LoadAsync(ct);

                _logger.LogInformation("Assignment updated successfully. AssignmentId: {AssignmentId}, UserId: {UserId}, FinalRuleId: {FinalRuleId}, NewEffectiveFrom: {NewEffectiveFrom}",
                    assignment.Id, userId, assignment.WorkWeekRuleId, effectiveFrom);

                return new Result<AssignWorkWeek>
                {
                    Success = true,
                    Data = assignment,
                    Message = "Assignment updated successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating assignment. UserId: {UserId}, CurrentRuleId: {CurrentRuleId}", userId, currentRuleId);
                return new Result<AssignWorkWeek>
                {
                    Success = false,
                    Message = $"Error updating assignment: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<BulkUpdateResultDto>> BulkUpdateAssignmentsAsync(BulkUpdateAssignWorkWeekDto dto, CancellationToken ct = default)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting bulk update assignments operation. OperationId: {OperationId}, RuleId: {RuleId}, UserCount: {UserCount}, NewEffectiveFrom: {NewEffectiveFrom}, AdminId: {AdminId}",
                operationId, dto?.RuleId, dto?.UserIds?.Count, dto?.NewEffectiveFrom, dto?.AdminId);

            try
            {
                if (dto is null)
                {
                    _logger.LogWarning("Bulk update failed - null DTO. OperationId: {OperationId}", operationId);
                    return new Result<BulkUpdateResultDto>
                    {
                        Success = false,
                        Message = "Update data cannot be null.",
                        StatusCode = "400"
                    };
                }

                // Validate admin
                var adminValidation = await ValidateAdminAsync(dto.AdminId, ct);
                if (!adminValidation.Success)
                {
                    _logger.LogWarning("Admin validation failed in bulk update. OperationId: {OperationId}, AdminId: {AdminId}, Error: {Error}",
                        operationId, dto.AdminId, adminValidation.Message);
                    return new Result<BulkUpdateResultDto>
                    {
                        Success = false,
                        Message = adminValidation.Message,
                        StatusCode = adminValidation.StatusCode
                    };
                }

                // Validate effective date
                var dateValidation = ValidateEffectiveDate(dto.NewEffectiveFrom);
                if (!dateValidation.Success)
                {
                    _logger.LogWarning("Effective date validation failed in bulk update. OperationId: {OperationId}, NewEffectiveFrom: {NewEffectiveFrom}, Error: {Error}",
                        operationId, dto.NewEffectiveFrom, dateValidation.Message);
                    return new Result<BulkUpdateResultDto>
                    {
                        Success = false,
                        Message = dateValidation.Message,
                        StatusCode = "400"
                    };
                }

                var errors = new List<string>();
                var updated = 0;
                var notFound = 0;

                _logger.LogDebug("Processing bulk update for users. OperationId: {OperationId}, UserCount: {UserCount}",
                    operationId, dto.UserIds.Count);

                foreach (var userId in dto.UserIds)
                {
                    try
                    {
                        var assignment = await _db.AssignWorkWeeks
                            .FirstOrDefaultAsync(a => a.UserId == userId && a.WorkWeekRuleId == dto.RuleId, ct);

                        if (assignment == null)
                        {
                            notFound++;
                            _logger.LogDebug("Assignment not found for user in bulk update. OperationId: {OperationId}, UserId: {UserId}, RuleId: {RuleId}",
                                operationId, userId, dto.RuleId);
                            errors.Add($"Assignment not found for user {userId}");
                            continue;
                        }

                        _logger.LogDebug("Updating assignment in bulk operation. OperationId: {OperationId}, UserId: {UserId}, AssignmentId: {AssignmentId}, OldEffectiveFrom: {OldEffectiveFrom}, NewEffectiveFrom: {NewEffectiveFrom}",
                            operationId, userId, assignment.Id, assignment.EffectiveFrom, dto.NewEffectiveFrom);

                        assignment.EffectiveFrom = dto.NewEffectiveFrom;
                        assignment.AdminId = dto.AdminId;
                        updated++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error updating assignment for user in bulk operation. OperationId: {OperationId}, UserId: {UserId}",
                            operationId, userId);
                        errors.Add($"User {userId}: {ex.Message}");
                    }
                }

                await _db.SaveChangesAsync(ct);

                _logger.LogInformation("Bulk update assignments completed. OperationId: {OperationId}, Updated: {Updated}, NotFound: {NotFound}, Errors: {ErrorCount}",
                    operationId, updated, notFound, errors.Count);

                var result = new BulkUpdateResultDto(
                    dto.UserIds.Count,
                    updated,
                    notFound,
                    errors,
                    $"Updated {updated} assignments, {notFound} not found"
                );

                return new Result<BulkUpdateResultDto>
                {
                    Success = true,
                    Data = result,
                    Message = "Bulk update completed successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during bulk update assignments. OperationId: {OperationId}", operationId);
                return new Result<BulkUpdateResultDto>
                {
                    Success = false,
                    Message = $"Error during bulk update: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        // UPDATED QUERY METHODS WITH RESULT WRAPPER

        public async Task<Result<IReadOnlyList<EmployeeInfoDto>>> GetEmployeesWithAssignmentsAsync(CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving active employees with assignments");

            try
            {
                // 1) Get latest assignment per user (latest by EffectiveFrom, then CreatedAt)
                var latestAssigns = await _db.AssignWorkWeeks
                    .AsNoTracking()
                    .Include(a => a.WorkWeekRule)
                    .GroupBy(a => a.UserId)
                    .Select(g => g.OrderByDescending(x => x.EffectiveFrom)
                                  .ThenByDescending(x => x.CreatedAt)
                                  .First())
                    .ToListAsync(ct);

                if (latestAssigns.Count == 0)
                {
                    _logger.LogInformation("No assignments found.");
                    return new Result<IReadOnlyList<EmployeeInfoDto>>
                    {
                        Success = true,
                        Data = Array.Empty<EmployeeInfoDto>(),
                        Message = "No assignments found",
                        StatusCode = "200"
                    };
                }

                var userIds = latestAssigns.Select(a => a.UserId).Distinct().ToList();

                // 2) Fetch SMS users for these userIds and keep only ACTIVE users
                var smsById = new Dictionary<Guid, UserResponse>();
                foreach (var uid in userIds)
                {
                    var res = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{uid}");
                    if (res?.Success == true &&
                        res.Data?.Id.HasValue == true &&
                        res.Data.Status == HRMS.Entity.Common.Enum.UserStatus.Active)
                    {
                        smsById[res.Data.Id!.Value] = res.Data!;
                    }
                    else if (res?.Data?.Status != HRMS.Entity.Common.Enum.UserStatus.Active)
                    {
                        _logger.LogDebug("Skipping inactive user {UserId} with status {Status}", uid, res?.Data?.Status);
                    }
                    else
                    {
                        _logger.LogWarning("SMS user lookup failed for {UserId}", uid);
                    }
                }

                // 3) Project to DTOs — pull DesignationName directly from SMS
                var employees = latestAssigns
                    .Where(a => smsById.ContainsKey(a.UserId))
                    .Select(a =>
                    {
                        var sms = smsById[a.UserId];

                        string fullName = string.Join(" ",
                            new[] { sms.FirstName, sms.MiddleName, sms.LastName }
                                .Where(s => !string.IsNullOrWhiteSpace(s)));

                        // Safe fallback if null/empty
                        var designationName = string.IsNullOrWhiteSpace(sms.DesignationName)
                            ? "N/A"
                            : sms.DesignationName!;

                        return new EmployeeInfoDto(
                            a.UserId,
                            sms.employeeId ?? "N/A",
                            string.IsNullOrWhiteSpace(fullName) ? "Unknown" : fullName,
                            sms.DepartmentName ?? "N/A",
                            designationName,                 // <-- new arg
                            a.EffectiveFrom,
                            a.WorkWeekRule?.RuleName
                        );
                    }).ToList();

                _logger.LogInformation("Active employees with assignments retrieved successfully. Count: {Count}", employees.Count);

                return new Result<IReadOnlyList<EmployeeInfoDto>>
                {
                    Success = true,
                    Data = employees.AsReadOnly(),
                    Message = "Active employees with assignments retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving active employees with assignments");
                return new Result<IReadOnlyList<EmployeeInfoDto>>
                {
                    Success = false,
                    Data = null,
                    Message = "Error retrieving active employees with assignments",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<IReadOnlyList<AssignWorkWeek>>> GetUserAssignmentsAsync(Guid userId, CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving user assignments. UserId: {UserId}", userId);

            try
            {
                var assignments = await _db.AssignWorkWeeks
                    .Include(a => a.WorkWeekRule)
                    .Where(a => a.UserId == userId)
                    .OrderByDescending(a => a.EffectiveFrom)
                    .ToListAsync(ct);

                _logger.LogInformation("User assignments retrieved successfully. UserId: {UserId}, Count: {Count}", userId, assignments.Count);

                return new Result<IReadOnlyList<AssignWorkWeek>>
                {
                    Success = true,
                    Data = assignments.AsReadOnly(),
                    Message = "User assignments retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user assignments. UserId: {UserId}", userId);
                return new Result<IReadOnlyList<AssignWorkWeek>>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving user assignments: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<IReadOnlyList<AssignWorkWeek>>> GetRuleAssignmentsAsync(int ruleId, CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving rule assignments. RuleId: {RuleId}", ruleId);

            try
            {
                var assignments = await _db.AssignWorkWeeks
                    .Include(a => a.WorkWeekRule)
                    .Where(a => a.WorkWeekRuleId == ruleId)
                    .OrderByDescending(a => a.CreatedAt)
                    .ToListAsync(ct);

                _logger.LogInformation("Rule assignments retrieved successfully. RuleId: {RuleId}, Count: {Count}", ruleId, assignments.Count);

                return new Result<IReadOnlyList<AssignWorkWeek>>
                {
                    Success = true,
                    Data = assignments.AsReadOnly(),
                    Message = "Rule assignments retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving rule assignments. RuleId: {RuleId}", ruleId);
                return new Result<IReadOnlyList<AssignWorkWeek>>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving rule assignments: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<AssignWorkWeek?>> GetAssignmentAsync(Guid userId, int ruleId, CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving specific assignment. UserId: {UserId}, RuleId: {RuleId}", userId, ruleId);

            try
            {
                var assignment = await _db.AssignWorkWeeks
                    .Include(a => a.WorkWeekRule)
                    .FirstOrDefaultAsync(a => a.UserId == userId && a.WorkWeekRuleId == ruleId, ct);

                if (assignment == null)
                {
                    _logger.LogWarning("Assignment not found. UserId: {UserId}, RuleId: {RuleId}", userId, ruleId);
                    return new Result<AssignWorkWeek?>
                    {
                        Success = false,
                        Data = null,
                        Message = "Assignment not found",
                        StatusCode = "404"
                    };
                }

                _logger.LogInformation("Assignment retrieved successfully. AssignmentId: {AssignmentId}, UserId: {UserId}, RuleId: {RuleId}, EffectiveFrom: {EffectiveFrom}",
                    assignment.Id, userId, ruleId, assignment.EffectiveFrom);

                return new Result<AssignWorkWeek?>
                {
                    Success = true,
                    Data = assignment,
                    Message = "Assignment retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving assignment. UserId: {UserId}, RuleId: {RuleId}", userId, ruleId);
                return new Result<AssignWorkWeek?>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving assignment: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<IReadOnlyList<AssignWorkWeek>>> GetAllAssignmentsAsync(CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving all assignments");

            try
            {
                var assignments = await _db.AssignWorkWeeks
                    .Include(a => a.WorkWeekRule)
                    .OrderByDescending(a => a.CreatedAt)
                    .ToListAsync(ct);

                _logger.LogInformation("All assignments retrieved successfully. Count: {Count}", assignments.Count);

                return new Result<IReadOnlyList<AssignWorkWeek>>
                {
                    Success = true,
                    Data = assignments.AsReadOnly(),
                    Message = "All assignments retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving all assignments");
                return new Result<IReadOnlyList<AssignWorkWeek>>
                {
                    Success = false,
                    Data = null,
                    Message = $"Error retrieving all assignments: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<bool>> RemoveUserAssignmentAsync(Guid userId, int ruleId, CancellationToken ct = default)
        {
            _logger.LogInformation("Removing user assignment. UserId: {UserId}, RuleId: {RuleId}", userId, ruleId);

            try
            {
                var assignment = await _db.AssignWorkWeeks
                    .FirstOrDefaultAsync(a => a.UserId == userId && a.WorkWeekRuleId == ruleId, ct);

                if (assignment is null)
                {
                    _logger.LogWarning("Assignment not found for removal. UserId: {UserId}, RuleId: {RuleId}", userId, ruleId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "Assignment not found",
                        StatusCode = "404"
                    };
                }

                _logger.LogDebug("Removing assignment from database. AssignmentId: {AssignmentId}, UserId: {UserId}, RuleId: {RuleId}",
                    assignment.Id, userId, ruleId);

                _db.AssignWorkWeeks.Remove(assignment);
                await _db.SaveChangesAsync(ct);

                _logger.LogInformation("Assignment removed successfully. AssignmentId: {AssignmentId}, UserId: {UserId}, RuleId: {RuleId}",
                    assignment.Id, userId, ruleId);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "Assignment removed successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error removing assignment. UserId: {UserId}, RuleId: {RuleId}", userId, ruleId);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Error removing assignment: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<bool>> RemoveAllUserAssignmentsAsync(Guid userId, CancellationToken ct = default)
        {
            _logger.LogInformation("Removing all user assignments. UserId: {UserId}", userId);

            try
            {
                var assignments = await _db.AssignWorkWeeks
                    .Where(a => a.UserId == userId)
                    .ToListAsync(ct);

                if (assignments.Count == 0)
                {
                    _logger.LogWarning("No assignments found for user removal. UserId: {UserId}", userId);
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "No assignments found for user",
                        StatusCode = "404"
                    };
                }

                _logger.LogDebug("Removing all assignments for user. UserId: {UserId}, AssignmentCount: {AssignmentCount}",
                    userId, assignments.Count);

                _db.AssignWorkWeeks.RemoveRange(assignments);
                await _db.SaveChangesAsync(ct);

                _logger.LogInformation("All user assignments removed successfully. UserId: {UserId}, RemovedCount: {RemovedCount}",
                    userId, assignments.Count);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = $"All {assignments.Count} assignments removed successfully for user",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error removing all user assignments. UserId: {UserId}", userId);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Error removing all user assignments: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<bool>> IsAssignmentExistsAsync(int workWeekRuleId, Guid userId, CancellationToken ct = default)
        {
            _logger.LogDebug("Checking assignment existence. WorkWeekRuleId: {WorkWeekRuleId}, UserId: {UserId}", workWeekRuleId, userId);

            try
            {
                var exists = await _db.AssignWorkWeeks
                    .AnyAsync(a => a.WorkWeekRuleId == workWeekRuleId &&
                                  a.UserId == userId, ct);

                _logger.LogDebug("Assignment existence check completed. WorkWeekRuleId: {WorkWeekRuleId}, UserId: {UserId}, Exists: {Exists}",
                    workWeekRuleId, userId, exists);

                return new Result<bool>
                {
                    Success = true,
                    Data = exists,
                    Message = exists ? "Assignment exists" : "Assignment does not exist",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking assignment existence. WorkWeekRuleId: {WorkWeekRuleId}, UserId: {UserId}",
                    workWeekRuleId, userId);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Error checking assignment existence: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<IReadOnlyList<EmployeeInfoDto>>> GetAllUsersWithOptionalAssignmentsAsync(int schoolId, CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving all active users with optional assignments for schoolId: {SchoolId}", schoolId);

            try
            {
                // Validate schoolId
                if (schoolId <= 0)
                {
                    return new Result<IReadOnlyList<EmployeeInfoDto>>
                    {
                        Success = false,
                        Message = "SchoolId is required and must be greater than 0",
                        StatusCode = "400"
                    };
                }

                // 1) Get all users from SMS system for specific school
                var allUsersResult = await _userClient.GetAsync<Result<List<UserResponse>>>($"{ApiConstants.GetAllUsers}/{schoolId}");

                if (!allUsersResult.Success || allUsersResult.Data == null)
                {
                    _logger.LogWarning("Failed to retrieve users from SMS system for schoolId: {SchoolId}", schoolId);
                    return new Result<IReadOnlyList<EmployeeInfoDto>>
                    {
                        Success = false,
                        Message = "Failed to retrieve users from SMS system",
                        StatusCode = "500"
                    };
                }

                // Filter for active users only and users belonging to the specific school
                var activeUsers = allUsersResult.Data
                    .Where(u => u.Id.HasValue &&
                               u.SchoolId == schoolId &&
                               u.Status == HRMS.Entity.Common.Enum.UserStatus.Active)
                    .ToList();

                if (activeUsers.Count == 0)
                {
                    _logger.LogInformation("No active users found in SMS system for schoolId: {SchoolId}", schoolId);
                    return new Result<IReadOnlyList<EmployeeInfoDto>>
                    {
                        Success = true,
                        Data = Array.Empty<EmployeeInfoDto>(),
                        Message = "No active users found for this school",
                        StatusCode = "200"
                    };
                }

                var userIds = activeUsers.Select(u => u.Id!.Value).ToList();

                // 2) Get latest assignment per user (if any) - filter by users from this school only
                var latestAssignments = await _db.AssignWorkWeeks
                    .AsNoTracking()
                    .Include(a => a.WorkWeekRule)
                    .Where(a => userIds.Contains(a.UserId))
                    .GroupBy(a => a.UserId)
                    .Select(g => g.OrderByDescending(x => x.Id).First())
                    .ToListAsync(ct);

                // 3) Create a dictionary for quick lookup of assignments
                var assignmentsByUser = latestAssignments.ToDictionary(a => a.UserId, a => a);

                // 4) Project all active users to DTOs
                var employees = activeUsers.Select(user =>
                {
                    string fullName = string.Join(" ",
                        new[] { user.FirstName, user.MiddleName, user.LastName }
                            .Where(s => !string.IsNullOrWhiteSpace(s)));

                    assignmentsByUser.TryGetValue(user.Id!.Value, out var assignment);

                    var designationName = string.IsNullOrWhiteSpace(user.DesignationName)
                        ? "N/A"
                        : user.DesignationName!;

                    return new EmployeeInfoDto(
                        user.Id!.Value,
                        user.employeeId ?? "N/A",
                        string.IsNullOrWhiteSpace(fullName) ? "Unknown" : fullName,
                        user.DepartmentName ?? "N/A",
                        designationName,                    // <-- new arg
                        assignment?.EffectiveFrom,
                        assignment?.WorkWeekRule?.RuleName
                    );
                }).ToList();

                _logger.LogInformation("Active users with optional assignments retrieved successfully for schoolId: {SchoolId}. Count: {Count}", schoolId, employees.Count);

                return new Result<IReadOnlyList<EmployeeInfoDto>>
                {
                    Success = true,
                    Data = employees.AsReadOnly(),
                    Message = "Active users with optional assignments retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving active users with optional assignments for schoolId: {SchoolId}", schoolId);
                return new Result<IReadOnlyList<EmployeeInfoDto>>
                {
                    Success = false,
                    Data = null,
                    Message = "Error retrieving active users with optional assignments",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }
    }
}
