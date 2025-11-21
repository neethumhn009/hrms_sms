using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HRMS.Entity.DTO;
using HRMS.Entity.Models;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using HRMS.Services.Common.Behaviors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static HRMS.Entity.Models.WorkWeekExtensions;
using HRMS.Services.Common;

namespace HRMS.Services.Repositories
{
    public class WorkWeekRepository : IWorkWeekRepository
    {
        private readonly ApplicationDbContext _db;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<WorkWeekRepository> _logger;

        public WorkWeekRepository(
            ApplicationDbContext db, 
            IGenericUserClientRepository userClient,
            ILogger<WorkWeekRepository> logger)
        {
            _db = db;
            _userClient = userClient;
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        private static int NormalizeWeek(int value, bool zeroAllowed)
        {
            if (value is >= 1 and <= 5) return value;
            if (zeroAllowed && value is >= 0 and <= 4) return value + 1;
            throw new ArgumentOutOfRangeException(nameof(value),
                "WeekNumber must be 1..5, or 0..4 when IsHalfDay=false.");
        }

        private static int NormalizeDay(int value, bool zeroAllowed)
        {
            if (value is >= 1 and <= 7) return value;
            if (zeroAllowed && value is >= 0 and <= 6) return value + 1;
            throw new ArgumentOutOfRangeException(nameof(value),
                "DayOfWeek must be 1..7, or 0..6 when IsHalfDay=false.");
        }

        private static (bool IsValid, string ErrorMessage) ValidateOffAndHalfDayConflicts(
            List<WorkWeekCellKey>? offCells,
            List<WorkWeekCellKey>? halfCells)
        {
            // Return valid if either list is null or empty
            if (offCells == null || halfCells == null || !offCells.Any() || !halfCells.Any())
                return (true, string.Empty);

            // Create sets of day identifiers for conflict detection
            var offDays = offCells.Select(c => $"{c.WeekNumber}-{c.DayOfWeek}").ToHashSet();
            var halfDays = halfCells.Select(c => $"{c.WeekNumber}-{c.DayOfWeek}").ToHashSet();

            // Find conflicting days
            var conflicts = offDays.Intersect(halfDays).ToList();

            if (!conflicts.Any())
                return (true, string.Empty);

            // Format conflict message with day names
            var conflictMessages = conflicts.Select(conflict =>
            {
                var parts = conflict.Split('-');
                var week = parts[0];
                var day = int.Parse(parts[1]);
                var dayName = day switch
                {
                    1 => "Monday",
                    2 => "Tuesday",
                    3 => "Wednesday",
                    4 => "Thursday",
                    5 => "Friday",
                    6 => "Saturday",
                    7 => "Sunday",
                    _ => $"Day{day}"
                };
                return $"Week {week} {dayName}";
            });

            return (false, $"Conflict: The same day cannot be both full off-day and half-day. Conflicting days: {string.Join(", ", conflictMessages)}");
        }

        public async Task<Result<WorkWeek>> CreateAsync(CreateWorkWeekDto dto, CancellationToken ct = default)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting WorkWeek creation operation. OperationId: {OperationId}, AdminId: {AdminId}, RuleName: {RuleName}, SchoolId: {SchoolId}", 
                operationId, dto?.AdminId, dto?.RuleName, dto?.SchoolId);

            try
            {
                if (dto.AdminId == null)
                {
                    _logger.LogWarning("WorkWeek creation failed - AdminId is required. OperationId: {OperationId}", operationId);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = "AdminId is required.",
                        StatusCode = "400"
                    };
                }

                _logger.LogDebug("Validating admin user. OperationId: {OperationId}, AdminId: {AdminId}", operationId, dto.AdminId.Value);
                var adminValidationResult = await AdminValidation.ValidateAdminAsync(_userClient, dto.AdminId.Value);
                if (adminValidationResult != null)
                {
                    _logger.LogWarning("WorkWeek creation failed - Invalid or unauthorized admin. OperationId: {OperationId}, AdminId: {AdminId}", 
                        operationId, dto.AdminId.Value);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = "Invalid or unauthorized admin.",
                        StatusCode = "403"
                    };
                }

                if (dto is null)
                {
                    _logger.LogWarning("WorkWeek creation failed - DTO cannot be null. OperationId: {OperationId}", operationId);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = "DTO cannot be null.",
                        StatusCode = "400"
                    };
                }

                if (string.IsNullOrWhiteSpace(dto.RuleName))
                {
                    _logger.LogWarning("WorkWeek creation failed - RuleName is required. OperationId: {OperationId}", operationId);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = "RuleName is required.",
                        StatusCode = "400"
                    };
                }

                _logger.LogDebug("Validating off-day and half-day conflicts. OperationId: {OperationId}, OffCells: {OffCells}, HalfCells: {HalfCells}", 
                    operationId, dto.OffCells?.Count ?? 0, dto.HalfCells?.Count ?? 0);

                // Validate off-day and half-day conflicts
                var conflictValidation = ValidateOffAndHalfDayConflicts(dto.OffCells, dto.HalfCells);
                if (!conflictValidation.IsValid)
                {
                    _logger.LogWarning("WorkWeek creation failed - Conflict validation failed. OperationId: {OperationId}, Error: {Error}", 
                        operationId, conflictValidation.ErrorMessage);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = conflictValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                _logger.LogDebug("Checking for duplicate OffDayName. OperationId: {OperationId}, OffDayName: {OffDayName}, SchoolId: {SchoolId}", 
                    operationId, dto.OffDayName, dto.SchoolId);

                // Check for duplicate OffDayName
                if (await IsOffDayNameDuplicateAsync(dto.OffDayName, dto.SchoolId, ct))
                {
                    _logger.LogWarning("WorkWeek creation failed - Duplicate OffDayName. OperationId: {OperationId}, OffDayName: {OffDayName}, SchoolId: {SchoolId}", 
                        operationId, dto.OffDayName, dto.SchoolId);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = "Duplicate OffDayName not allowed for this school.",
                        StatusCode = "409"
                    };
                }

                var zeroBasedAllowed = dto.IsHalfDay.HasValue && dto.IsHalfDay.Value == false;
                _logger.LogDebug("Creating WorkWeek rule. OperationId: {OperationId}, ZeroBasedAllowed: {ZeroBasedAllowed}", 
                    operationId, zeroBasedAllowed);

                var rule = new WorkWeek
                {
                    RuleName = dto.RuleName.Trim(),
                    Description = dto.Description?.Trim(),
                    OffDay = dto.OffDayName?.Trim(),
                    HalfDay = dto.IsHalfDay,
                    AdminId = dto.AdminId,
                    SchoolId = dto.SchoolId
                };

                // Initialize all 35 cells to Work (green)
                for (int week = 1; week <= 5; week++)
                    for (int dow = 1; dow <= 7; dow++)
                        rule.SetCell(week, dow, WorkDayType.Work);

                // Apply default OffDay across all weeks (optional)
                var defaultOffDow = ParseDayOfWeekName(dto.OffDayName);
                if (defaultOffDow.HasValue)
                {
                    _logger.LogDebug("Applying default OffDay. OperationId: {OperationId}, DefaultOffDay: {DefaultOffDay}", 
                        operationId, defaultOffDow.Value);
                    for (int week = 1; week <= 5; week++)
                        rule.SetCell(week, defaultOffDow.Value, WorkDayType.Off);
                }

                // Apply explicit Off cells
                if (dto.OffCells is { Count: > 0 })
                {
                    _logger.LogDebug("Applying explicit Off cells. OperationId: {OperationId}, Count: {Count}", 
                        operationId, dto.OffCells.Count);
                    foreach (var k in dto.OffCells)
                    {
                        var w = NormalizeWeek(k.WeekNumber, zeroBasedAllowed);
                        var d = NormalizeDay(k.DayOfWeek, zeroBasedAllowed);
                        rule.SetCell(w, d, WorkDayType.Off);
                    }
                }

                // Apply explicit Half cells (override)
                if (dto.HalfCells is { Count: > 0 })
                {
                    _logger.LogDebug("Applying explicit Half cells. OperationId: {OperationId}, Count: {Count}", 
                        operationId, dto.HalfCells.Count);
                    foreach (var k in dto.HalfCells)
                    {
                        var w = NormalizeWeek(k.WeekNumber, zeroBasedAllowed);
                        var d = NormalizeDay(k.DayOfWeek, zeroBasedAllowed);
                        rule.SetCell(w, d, WorkDayType.Half);
                    }
                }

                _logger.LogDebug("Saving WorkWeek rule to database. OperationId: {OperationId}", operationId);
                await _db.WorkWeeks.AddAsync(rule, ct);
                await _db.SaveChangesAsync(ct);

                _logger.LogInformation("WorkWeek rule created successfully. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}, RuleName: {RuleName}", 
                    operationId, rule.Id, rule.RuleName);

                return new Result<WorkWeek>
                {
                    Success = true,
                    Data = rule,
                    Message = "WorkWeek rule created successfully.",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating WorkWeek rule. OperationId: {OperationId}, AdminId: {AdminId}, RuleName: {RuleName}", 
                    operationId, dto?.AdminId, dto?.RuleName);
                return new Result<WorkWeek>
                {
                    Success = false,
                    Message = $"Error creating WorkWeek rule: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<WorkWeek>> GetByIdAsync(int id, CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving WorkWeek rule by ID. WorkWeekId: {WorkWeekId}", id);

            try
            {
                var entity = await _db.WorkWeeks.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                
                if (entity == null)
                {
                    _logger.LogWarning("WorkWeek rule not found. WorkWeekId: {WorkWeekId}", id);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = "WorkWeek rule not found.",
                        StatusCode = "404"
                    };
                }

                _logger.LogInformation("WorkWeek rule retrieved successfully. WorkWeekId: {WorkWeekId}, RuleName: {RuleName}", 
                    id, entity.RuleName);

                return new Result<WorkWeek>
                {
                    Success = true,
                    Data = entity,
                    Message = "WorkWeek rule retrieved successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving WorkWeek rule. WorkWeekId: {WorkWeekId}", id);
                return new Result<WorkWeek>
                {
                    Success = false,
                    Message = $"Error retrieving WorkWeek rule: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<IReadOnlyList<WorkWeek>>> ListAsync(CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving all WorkWeek rules");

            try
            {
                var entities = await _db.WorkWeeks.AsNoTracking().OrderBy(x => x.RuleName!).ToListAsync(ct);

                _logger.LogInformation("WorkWeek rules retrieved successfully. Count: {Count}", entities.Count);

                return new Result<IReadOnlyList<WorkWeek>>
                {
                    Success = true,
                    Data = entities.AsReadOnly(),
                    Message = $"Retrieved {entities.Count} WorkWeek rules successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving WorkWeek rules");
                return new Result<IReadOnlyList<WorkWeek>>
                {
                    Success = false,
                    Message = $"Error retrieving WorkWeek rules: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<IEnumerable<WorkWeek>>> GetBySchoolIdAsync(int schoolId, CancellationToken ct = default)
        {
            _logger.LogInformation("Retrieving WorkWeek rules by SchoolId. SchoolId: {SchoolId}", schoolId);

            try
            {
                var entities = await _db.WorkWeeks
                    .Where(w => w.SchoolId == schoolId)
                    .ToListAsync(ct);

                _logger.LogInformation("WorkWeek rules retrieved successfully for school. SchoolId: {SchoolId}, Count: {Count}", 
                    schoolId, entities.Count);

                return new Result<IEnumerable<WorkWeek>>
                {
                    Success = true,
                    Data = entities,
                    Message = $"Retrieved {entities.Count} WorkWeek rules for school {schoolId} successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving WorkWeek rules for school. SchoolId: {SchoolId}", schoolId);
                return new Result<IEnumerable<WorkWeek>>
                {
                    Success = false,
                    Message = $"Error retrieving WorkWeek rules for school {schoolId}: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<bool>> DeleteAsync(int id, CancellationToken ct = default)
        {
            _logger.LogInformation("Deleting WorkWeek rule. WorkWeekId: {WorkWeekId}", id);

            try
            {
                var entity = await _db.WorkWeeks.FindAsync(new object[] { id }, ct);
                if (entity is null)
                {
                    _logger.LogWarning("WorkWeek rule not found for deletion. WorkWeekId: {WorkWeekId}", id);
                    return new Result<bool>
                    {
                        Success = false,
                        Message = "WorkWeek rule not found.",
                        StatusCode = "404"
                    };
                }

                // --- Guard: block delete if assigned to any employees ---
                var assignedCount = await _db.AssignWorkWeeks
                    .AsNoTracking()
                    .Where(a => a.WorkWeekRuleId == id)
                    .CountAsync(ct);

                if (assignedCount > 0)
                {
                    _logger.LogWarning(
                        "Cannot delete WorkWeek rule; it is assigned to {Count} employee(s). WorkWeekId: {WorkWeekId}",
                        assignedCount, id);

                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        // You asked for this exact message semantics:
                        Message = $"This work week rule is assigned to {assignedCount} employee(s). Please unassign/reassign it before deleting.",
                        StatusCode = "409" // Conflict
                    };
                }
                // --- End guard ---

                _logger.LogDebug("Removing WorkWeek rule from database. WorkWeekId: {WorkWeekId}, RuleName: {RuleName}",
                    id, entity.RuleName);

                _db.WorkWeeks.Remove(entity);
                await _db.SaveChangesAsync(ct);

                _logger.LogInformation("WorkWeek rule deleted successfully. WorkWeekId: {WorkWeekId}, RuleName: {RuleName}",
                    id, entity.RuleName);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "WorkWeek rule deleted successfully.",
                    StatusCode = "200"
                };
            }
            catch (DbUpdateException ex)
            {
                // In case the DB FK is RESTRICT/NO ACTION and blocks the delete at DB layer.
                _logger.LogError(ex, "FK constraint prevented deletion. WorkWeekId: {WorkWeekId}", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "This work week rule is currently assigned to employees. Please unassign/reassign it before deleting.",
                    StatusCode = "409"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting WorkWeek rule. WorkWeekId: {WorkWeekId}", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Error deleting WorkWeek rule: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }


        public async Task<bool> IsOffDayNameDuplicateAsync(string? offDayName, int schoolId, CancellationToken ct = default)
        {
            _logger.LogDebug("Checking for duplicate OffDayName. OffDayName: {OffDayName}, SchoolId: {SchoolId}", 
                offDayName, schoolId);

            if (string.IsNullOrWhiteSpace(offDayName)) 
            {
                _logger.LogDebug("OffDayName is null or empty, returning false for duplicate check");
                return false;
            }

            try
            {
                var isDuplicate = await _db.WorkWeeks.AnyAsync(
                    w => w.OffDay == offDayName && w.SchoolId == schoolId, ct);

                _logger.LogDebug("Duplicate check completed. OffDayName: {OffDayName}, SchoolId: {SchoolId}, IsDuplicate: {IsDuplicate}", 
                    offDayName, schoolId, isDuplicate);

                return isDuplicate;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking for duplicate OffDayName. OffDayName: {OffDayName}, SchoolId: {SchoolId}", 
                    offDayName, schoolId);
                throw;
            }
        }

        public async Task<Result<WorkWeek>> UpdateAsync(int id, CreateWorkWeekDto dto, CancellationToken ct = default)
        {
            var operationId = Guid.NewGuid();
            _logger.LogInformation("Starting WorkWeek update operation. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}, AdminId: {AdminId}, RuleName: {RuleName}", 
                operationId, id, dto?.AdminId, dto?.RuleName);

            try
            {
                if (dto.AdminId == null)
                {
                    _logger.LogWarning("WorkWeek update failed - AdminId is required. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}", 
                        operationId, id);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = "AdminId is required.",
                        StatusCode = "400"
                    };
                }

                _logger.LogDebug("Validating admin user for update. OperationId: {OperationId}, AdminId: {AdminId}", 
                    operationId, dto.AdminId.Value);
                var adminValidationResult = await AdminValidation.ValidateAdminAsync(_userClient, dto.AdminId.Value);
                if (adminValidationResult != null)
                {
                    _logger.LogWarning("WorkWeek update failed - Invalid or unauthorized admin. OperationId: {OperationId}, AdminId: {AdminId}", 
                        operationId, dto.AdminId.Value);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = "Invalid or unauthorized admin.",
                        StatusCode = "403"
                    };
                }

                _logger.LogDebug("Retrieving existing WorkWeek rule for update. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}", 
                    operationId, id);
                var existingRule = await _db.WorkWeeks.FindAsync([id], ct);
                if (existingRule == null)
                {
                    _logger.LogWarning("WorkWeek update failed - WorkWeek rule not found. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}", 
                        operationId, id);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = "WorkWeek rule not found.",
                        StatusCode = "404"
                    };
                }

                if (string.IsNullOrWhiteSpace(dto.RuleName))
                {
                    _logger.LogWarning("WorkWeek update failed - RuleName is required. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}", 
                        operationId, id);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = "RuleName is required.",
                        StatusCode = "400"
                    };
                }

                _logger.LogDebug("Validating off-day and half-day conflicts for update. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}", 
                    operationId, id);

                // Validate off-day and half-day conflicts
                var conflictValidation = ValidateOffAndHalfDayConflicts(dto.OffCells, dto.HalfCells);
                if (!conflictValidation.IsValid)
                {
                    _logger.LogWarning("WorkWeek update failed - Conflict validation failed. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}, Error: {Error}", 
                        operationId, id, conflictValidation.ErrorMessage);
                    return new Result<WorkWeek>
                    {
                        Success = false,
                        Message = conflictValidation.ErrorMessage,
                        StatusCode = "400"
                    };
                }

                // Check for duplicate OffDayName
                if (!string.IsNullOrWhiteSpace(dto.OffDayName))
                {
                    _logger.LogDebug("Checking for duplicate OffDayName in update. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}, OffDayName: {OffDayName}", 
                        operationId, id, dto.OffDayName);
                    var duplicateExists = await IsDuplicateOffDayNameForUpdateAsync(dto.OffDayName, dto.SchoolId, id, ct);
                    if (duplicateExists)
                    {
                        _logger.LogWarning("WorkWeek update failed - Duplicate OffDayName. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}, OffDayName: {OffDayName}", 
                            operationId, id, dto.OffDayName);
                        return new Result<WorkWeek>
                        {
                            Success = false,
                            Message = "Duplicate OffDayName not allowed for this school.",
                            StatusCode = "409"
                        };
                    }
                }

                var zeroBasedAllowed = dto.IsHalfDay.HasValue && dto.IsHalfDay.Value == false;

                _logger.LogDebug("Updating WorkWeek rule properties. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}, OldRuleName: {OldRuleName}, NewRuleName: {NewRuleName}", 
                    operationId, id, existingRule.RuleName, dto.RuleName);

                // Update basic properties
                existingRule.RuleName = dto.RuleName.Trim();
                existingRule.Description = dto.Description?.Trim();
                existingRule.OffDay = dto.OffDayName?.Trim();
                existingRule.HalfDay = dto.IsHalfDay;
                existingRule.AdminId = dto.AdminId;
                existingRule.SchoolId = dto.SchoolId;

                // Reset all cells to Work (green)
                for (int week = 1; week <= 5; week++)
                    for (int dow = 1; dow <= 7; dow++)
                        existingRule.SetCell(week, dow, WorkDayType.Work);

                // Apply default OffDay across all weeks (optional)
                var defaultOffDow = ParseDayOfWeekName(dto.OffDayName);
                if (defaultOffDow.HasValue)
                {
                    _logger.LogDebug("Applying default OffDay for update. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}, DefaultOffDay: {DefaultOffDay}", 
                        operationId, id, defaultOffDow.Value);
                    for (int week = 1; week <= 5; week++)
                        existingRule.SetCell(week, defaultOffDow.Value, WorkDayType.Off);
                }

                // Apply explicit Off cells
                if (dto.OffCells is { Count: > 0 })
                {
                    _logger.LogDebug("Applying explicit Off cells for update. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}, Count: {Count}", 
                        operationId, id, dto.OffCells.Count);
                    foreach (var k in dto.OffCells)
                    {
                        var w = NormalizeWeek(k.WeekNumber, zeroBasedAllowed);
                        var d = NormalizeDay(k.DayOfWeek, zeroBasedAllowed);
                        existingRule.SetCell(w, d, WorkDayType.Off);
                    }
                }

                // Apply explicit Half cells (override)
                if (dto.HalfCells is { Count: > 0 })
                {
                    _logger.LogDebug("Applying explicit Half cells for update. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}, Count: {Count}", 
                        operationId, id, dto.HalfCells.Count);
                    foreach (var k in dto.HalfCells)
                    {
                        var w = NormalizeWeek(k.WeekNumber, zeroBasedAllowed);
                        var d = NormalizeDay(k.DayOfWeek, zeroBasedAllowed);
                        existingRule.SetCell(w, d, WorkDayType.Half);
                    }
                }

                _logger.LogDebug("Saving WorkWeek rule updates to database. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}", 
                    operationId, id);
                await _db.SaveChangesAsync(ct);

                _logger.LogInformation("WorkWeek rule updated successfully. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}, RuleName: {RuleName}", 
                    operationId, id, existingRule.RuleName);

                return new Result<WorkWeek>
                {
                    Success = true,
                    Data = existingRule,
                    Message = "WorkWeek rule updated successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating WorkWeek rule. OperationId: {OperationId}, WorkWeekId: {WorkWeekId}, AdminId: {AdminId}", 
                    operationId, id, dto?.AdminId);
                return new Result<WorkWeek>
                {
                    Success = false,
                    Message = $"Error updating WorkWeek rule: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<bool> IsDuplicateOffDayNameForUpdateAsync(string? offDayName, int schoolId, int excludeId, CancellationToken ct = default)
        {
            _logger.LogDebug("Checking for duplicate OffDayName for update. OffDayName: {OffDayName}, SchoolId: {SchoolId}, ExcludeId: {ExcludeId}", 
                offDayName, schoolId, excludeId);

            if (string.IsNullOrWhiteSpace(offDayName)) 
            {
                _logger.LogDebug("OffDayName is null or empty, returning false for duplicate check in update");
                return false;
            }

            try
            {
                var isDuplicate = await _db.WorkWeeks.AnyAsync(
                    w => w.OffDay == offDayName && w.SchoolId == schoolId && w.Id != excludeId, ct);

                _logger.LogDebug("Duplicate check for update completed. OffDayName: {OffDayName}, SchoolId: {SchoolId}, ExcludeId: {ExcludeId}, IsDuplicate: {IsDuplicate}", 
                    offDayName, schoolId, excludeId, isDuplicate);

                return isDuplicate;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking for duplicate OffDayName for update. OffDayName: {OffDayName}, SchoolId: {SchoolId}, ExcludeId: {ExcludeId}", 
                    offDayName, schoolId, excludeId);
                throw;
            }
        }
    }
}