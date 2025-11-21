using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.SalaryRevisionDTO;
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
namespace HRMS.Services.Repositories
{
    public class SalaryRevisionService : ISalaryRevisionService  
    {
        private readonly ApplicationDbContext _db;
        private readonly IGenericUserClientRepository _userClient;
        private readonly ILogger<SalaryRevisionService> _logger;

        public SalaryRevisionService(
            ApplicationDbContext db,
            IGenericUserClientRepository userClient,
            ILogger<SalaryRevisionService> logger)
        {
            _db = db;
            _userClient = userClient;
            _logger = logger;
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

            // Optional: still enforce school match when caller passed a schoolId
            if (schoolId.HasValue && res.Data.SchoolId != schoolId.Value)
                return (false, "Admin does not belong to the specified SchoolId.");

            return (true, "");
        }



        //public Task<Result<IEnumerable<SalaryRevisionDto>>> GetAllBySchoolAsync(int schoolId)
        //{
        //    var now = DateTime.UtcNow; // or tenant/local time if you prefer
        //    return GetAllBySchoolAsync(schoolId, now.Year, now.Month);
        //}

        // New overload that accepts year/month but DOES NOT change your existing logic.
        public async Task<Result<IEnumerable<SalaryRevisionDto>>> GetAllBySchoolAsync(int schoolId, int year, int month)
        {
            _logger.LogInformation("SalaryRevision GetAllBySchoolAsync started for schoolId={SchoolId}, period={Month}/{Year}", schoolId, month, year);

            try
            {
                // 1) Active users from SMS (statusFilter=0 => Active/Onboarding depending on your SMS)
                var userResult = await _userClient.GetAsync<Result<IEnumerable<UserResponse>>>(
                    $"{ApiConstants.GetAllUsers}/{schoolId}?statusFilter=0");

                var users = userResult?.Data ?? Enumerable.Empty<UserResponse>();
                var activeUsers = users
                    .Where(u => u.Id.HasValue && u.Status == UserStatus.Active)
                    .ToList();

                if (activeUsers.Count == 0)
                {
                    return new Result<IEnumerable<SalaryRevisionDto>>
                    {
                        Success = true,
                        Data = Array.Empty<SalaryRevisionDto>(),
                        Message = "No active users found for this school.",
                        StatusCode = "200"
                    };
                }

                var userIds = activeUsers
                    .Select(u => u.Id!.Value)
                    .Distinct()
                    .ToList();

                var periodStart = new DateTime(year, month, 1);
                var periodEnd = periodStart.AddMonths(1).AddDays(-1);

                // 2) Latest effective assignment per user (<= periodEnd)
                // If AssignSalaryStructures has a SchoolId column, include: .Where(a => a.SchoolId == schoolId)
                var latestAssignmentIds = await _db.AssignSalaryStructures
                    .AsNoTracking()
                    .Where(a => userIds.Contains(a.UserId))
                    .Where(a => a.EffectiveFrom <= periodEnd)
                    .GroupBy(a => a.UserId)
                    .Select(g => g
                        .OrderByDescending(a => a.EffectiveFrom)
                        .ThenByDescending(a => a.Id)
                        .Select(a => a.Id)
                        .FirstOrDefault())
                    .ToListAsync();

                // Remove zeros (users with no assignment)
                latestAssignmentIds = latestAssignmentIds
                    .Where(id => id != 0)
                    .Distinct()
                    .ToList();

                if (latestAssignmentIds.Count == 0)
                {
                    return new Result<IEnumerable<SalaryRevisionDto>>
                    {
                        Success = true,
                        Data = Array.Empty<SalaryRevisionDto>(),
                        Message = "No users have an effective assigned salary structure for the requested month.",
                        StatusCode = "200"
                    };
                }

                // 3) Load the concrete assignments + structure + items
                var assignments = await _db.AssignSalaryStructures
                    .AsNoTracking()
                    .Where(a => latestAssignmentIds.Contains(a.Id) && a.IsActive)
                    .Include(a => a.Structure)
                        .ThenInclude(s => s.Items)
                        .ThenInclude(i => i.Component)
                    .ToListAsync();

                if (assignments.Count == 0)
                {
                    return new Result<IEnumerable<SalaryRevisionDto>>
                    {
                        Success = true,
                        Data = Array.Empty<SalaryRevisionDto>(),
                        Message = "No active assigned salary structures were found.",
                        StatusCode = "200"
                    };
                }

                // SMS user lookup
                var smsById = activeUsers.ToDictionary(u => u.Id!.Value, u => u);

                // 4) Latest SalaryRevision snapshot per assignment (if any) within this school
                var assignmentIds = assignments.Select(a => a.Id).ToList();

                var latestRevisionIds = await _db.SalaryRevisions
                    .AsNoTracking()
                    .Where(r => r.SchoolId == schoolId && assignmentIds.Contains(r.AssignmentId))
                    .GroupBy(r => r.AssignmentId)
                    .Select(g => g.Max(r => r.Id))
                    .ToListAsync();

                var latestRevisions = await _db.SalaryRevisions
                    .AsNoTracking()
                    .Where(r => latestRevisionIds.Contains(r.Id))
                    .Include(r => r.Items)
                    .ToListAsync();

                var revByAssignment = latestRevisions.ToDictionary(r => r.AssignmentId, r => r);

                // 5) Build rows ONLY for users with assignment; DO NOT create placeholders
                var rows = new List<SalaryRevisionDto>();

                foreach (var a in assignments)
                {
                    // ensure SMS user exists and is active
                    if (!smsById.TryGetValue(a.UserId, out var u)) continue;

                    if (revByAssignment.TryGetValue(a.Id, out var rev))
                    {
                        rows.Add(new SalaryRevisionDto
                        {
                            AssignmentId = a.Id,
                            UserId = a.UserId,
                            EmpId = u.employeeId,
                            FirstName = u.FirstName,
                            MiddleName = u.MiddleName ?? string.Empty,
                            LastName = u.LastName,
                            GrossSalary = rev.GrossSalary,
                            Components = (rev.Items ?? new List<SalaryRevisionItem>())
                                .OrderBy(i => i.ComponentName)
                                .Select(i => new SalaryRevisionItemDto
                                {
                                    ComponentId = i.ComponentId,
                                    ComponentName = i.ComponentName,
                                    Amount = i.Amount,
                                    IsManual = i.IsManual
                                }).ToList()
                        });
                    }
                    else
                    {
                        // No revision yet — project from assignment’s structure items
                        var grossFromName = a.Structure.Items
                            .FirstOrDefault(i => i.Component != null &&
                                                 i.Component.ComponentName != null &&
                                                 i.Component.ComponentName.Equals("Gross Salary", StringComparison.OrdinalIgnoreCase))
                            ?.Amount;

                        var grossFromManual = a.Structure.Items.FirstOrDefault(i => i.IsManual)?.Amount;
                        var gross = grossFromName ?? grossFromManual ?? 0m;

                        rows.Add(new SalaryRevisionDto
                        {
                            AssignmentId = a.Id,
                            UserId = a.UserId,
                            EmpId = u.employeeId,
                            FirstName = u.FirstName,
                            MiddleName = u.MiddleName ?? string.Empty,
                            LastName = u.LastName,
                            GrossSalary = gross,
                            Components = a.Structure.Items.Select(i => new SalaryRevisionItemDto
                            {
                                ComponentId = i.ComponentId,
                                ComponentName = i.Component?.ComponentName ?? string.Empty,
                                Amount = i.Amount,
                                IsManual = i.IsManual
                            }).ToList()
                        });
                    }
                }

                _logger.LogInformation(
                    "SalaryRevision GetAllBySchoolAsync completed (filtered to users with assignment) for schoolId={SchoolId}, period={Month}/{Year} with {Count} rows",
                    schoolId, month, year, rows.Count);

                return new Result<IEnumerable<SalaryRevisionDto>>
                {
                    Success = true,
                    Data = rows,
                    Message = "Salary revision list retrieved successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in SalaryRevision GetAllBySchoolAsync for schoolId={SchoolId}, period={Month}/{Year}", schoolId, month, year);
                return new Result<IEnumerable<SalaryRevisionDto>>
                {
                    Success = false,
                    Data = Array.Empty<SalaryRevisionDto>(),
                    Message = "Failed to retrieve salary revision list",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }



        public async Task<Result<SalaryRevisionDto?>> GetRevisionByUserAsync(Guid userId, int schoolId)
        {
            _logger.LogInformation("SalaryRevision.GetByUser: user={UserId}, school={SchoolId}", userId, schoolId);

            if (userId == Guid.Empty)
                return new() { Success = false, Data = null, Message = "userId is required.", StatusCode = "422" };
            if (schoolId <= 0)
                return new() { Success = false, Data = null, Message = "schoolId is required.", StatusCode = "422" };

            try
            {
                // 1) Prefer the newest revision snapshot for this user in this school
                var rev = await _db.SalaryRevisions
                    .AsNoTracking()
                    .Where(r => r.UserId == userId && r.SchoolId == schoolId)
                    .OrderByDescending(r => r.EffectiveDate)
                    .ThenByDescending(r => r.Id)
                    .Include(r => r.Items)
                    .FirstOrDefaultAsync();


                if (rev != null)
                {
                    // NEW: fetch assignment to get its Structure name and EffectiveFrom
                    var revAssignment = await _db.AssignSalaryStructures
                        .AsNoTracking()
                        .Include(a => a.Structure)
                        .FirstOrDefaultAsync(a => a.Id == rev.AssignmentId);

                    var structureName =
                        revAssignment?.Structure?.GetType().GetProperty("StructureName")?.GetValue(revAssignment.Structure)?.ToString()
                        ?? revAssignment?.Structure?.GetType().GetProperty("Name")?.GetValue(revAssignment.Structure)?.ToString();

                    // ⭐ EffectiveFrom from the assignment (if found)
                    var effectiveFrom = revAssignment?.EffectiveFrom;

                    var dto = new SalaryRevisionDto
                    {
                        AssignmentId = rev.AssignmentId,
                        UserId = rev.UserId,
                        GrossSalary = rev.GrossSalary,
                        SalaryStructureName = structureName,
                        EffectiveFrom = effectiveFrom,          // ⭐ NEW

                        Components = rev.Items
                            .OrderBy(i => i.ComponentName)
                            .Select(i => new SalaryRevisionItemDto
                            {
                                ComponentId = i.ComponentId,
                                ComponentName = i.ComponentName,
                                Amount = i.Amount,
                                IsManual = i.IsManual
                            }).ToList()
                    };

                    return new()
                    {
                        Success = true,
                        Data = dto,
                        Message = "Latest salary revision fetched",
                        StatusCode = "200"
                    };
                }


                // 2) Fallback: build from the user's active assignment + its structure
                var assignment = await _db.AssignSalaryStructures
                     .AsNoTracking()
                     .Where(a => a.UserId == userId && a.IsActive)
                     .OrderByDescending(a => a.Id)
                     .FirstOrDefaultAsync();

                if (assignment == null)
                    return new() { Success = false, Data = null, Message = "Active assignment not found", StatusCode = "404" };

                var structure = await _db.SalaryStructures
                    .AsNoTracking()
                    .Include(s => s.Items).ThenInclude(i => i.Component)
                    .FirstOrDefaultAsync(s => s.Id == assignment.StructureId);

                if (structure == null)
                    return new() { Success = false, Data = null, Message = "Salary structure not found", StatusCode = "404" };

                // Try both common property names
                var fallbackStructureName =
                    structure.GetType().GetProperty("StructureName")?.GetValue(structure)?.ToString()
                    ?? structure.GetType().GetProperty("Name")?.GetValue(structure)?.ToString();

                var fallback = new SalaryRevisionDto
                {
                    AssignmentId = assignment.Id,
                    UserId = assignment.UserId,
                    GrossSalary = structure.Items.FirstOrDefault(c => c.IsManual)?.Amount ?? 0m,
                    SalaryStructureName = fallbackStructureName,
                    EffectiveFrom = assignment.EffectiveFrom,   // ⭐ NEW

                    Components = structure.Items
                        .OrderBy(i => i.Component.ComponentName)
                        .Select(i => new SalaryRevisionItemDto
                        {
                            ComponentId = i.ComponentId,
                            ComponentName = i.Component.ComponentName,
                            Amount = i.Amount,
                            IsManual = i.IsManual
                        }).ToList()
                };


                return new()
                {
                    Success = true,
                    Data = fallback,
                    Message = "Salary structure (no revision yet)",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryRevision.GetByUser failed: user={UserId}, school={SchoolId}", userId, schoolId);
                return new()
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to fetch salary revision",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        public async Task<Result<bool>> UpdateSalaryRevisionAsync(int assignmentId, EditSalaryRevisionDto dto)
        {
            _logger.LogInformation("SalaryRevision.Update: assignment={AssignmentId}, school={SchoolId}, updates={Count}",
                assignmentId, dto.SchoolId, dto.UpdatedComponents?.Count ?? 0);

            if (assignmentId <= 0)
                return new() { Success = false, Data = false, Message = "assignmentId is required.", StatusCode = "422" };
            if (dto.SchoolId <= 0)
                return new() { Success = false, Data = false, Message = "schoolId is required.", StatusCode = "422" };
            if (dto.AdminId == Guid.Empty)
                return new() { Success = false, Data = false, Message = "adminId is required.", StatusCode = "422" };

            var adminCheck = await AssertHrmsAdminAsync(dto.AdminId, dto.SchoolId);
            if (!adminCheck.Ok)
                return new() { Success = false, Data = false, Message = adminCheck.Message, StatusCode = "403" };

            try
            {
                // 1) Load assignment (tracked) but load structure AS NO TRACKING so we don't mutate shared rows.
                var assignment = await _db.AssignSalaryStructures
                    .AsNoTracking()   // don't track assignment either; we don't modify it
                    .FirstOrDefaultAsync(a => a.Id == assignmentId && a.IsActive);

                if (assignment is null)
                    return new() { Success = false, Data = false, Message = "Assignment not found", StatusCode = "404" };

                // Validate user school via SMS
                try
                {
                    var smsUser = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{assignment.UserId}");
                    if (smsUser?.Success != true || smsUser.Data is null)
                        return new() { Success = false, Data = false, Message = "User not found in SMS.", StatusCode = "404" };

                    if (smsUser.Data.SchoolId != dto.SchoolId)
                        return new() { Success = false, Data = false, Message = "User is not part of this school.", StatusCode = "403" };
                }
                catch
                {
                    return new() { Success = false, Data = false, Message = "Failed to validate user with SMS.", StatusCode = "502" };
                }

                // 2) Load structure + items/components AS NO TRACKING (never persist changes to these)
                var structure = await _db.SalaryStructures
                    .AsNoTracking()
                    .Include(s => s.Items)
                        .ThenInclude(i => i.Component)
                    .FirstOrDefaultAsync(s => s.Id == assignment.StructureId);

                if (structure is null)
                    return new() { Success = false, Data = false, Message = "Salary structure not found.", StatusCode = "404" };

                // 3) Create a working copy of items (detached from EF)
                var working = structure.Items.Select(i => new
                {
                    i.ComponentId,
                    i.IsManual,
                    Amount = i.Amount,
                    Component = i.Component  // safe to reuse for flags/percent; it’s also no-tracking
                }).ToList();

                // Index for convenience
                var byId = working.ToDictionary(x => x.ComponentId, x => x);

                // 4) Apply requested updates (disallow Net & negative)
                foreach (var kv in dto.UpdatedComponents)
                {
                    var componentId = kv.Key;
                    var newAmount = kv.Value;

                    if (newAmount < 0)
                        return new() { Success = false, Data = false, Message = "Amount cannot be negative.", StatusCode = "422" };

                    if (!byId.TryGetValue(componentId, out var w))
                        return new() { Success = false, Data = false, Message = $"Component {componentId} not found in structure.", StatusCode = "404" };

                    if (w.Component.IsNet)
                        return new() { Success = false, Data = false, Message = "Net Salary cannot be updated directly.", StatusCode = "422" };

                    if (!w.IsManual)
                    {
                        // If you allow overriding non-manual components explicitly, keep this.
                        // If you want percent-based derived components to be read-only, return 422 here instead.
                    }

                    // Because 'w' is an anonymous type, rebuild a new mutable record for this item
                    var updated = new
                    {
                        w.ComponentId,
                        w.IsManual,
                        Amount = newAmount,
                        w.Component
                    };
                    working[working.FindIndex(x => x.ComponentId == componentId)] = updated;
                    byId[componentId] = updated;
                }

                foreach (var w in working.ToList())
                {
                    var comp = w.Component;
                    if (!w.IsManual && comp.ParentComponentNameId.HasValue && comp.Percent.HasValue)
                    {
                        if (byId.TryGetValue(comp.ParentComponentNameId.Value, out var p))
                        {
                            var calc = Math.Round(p.Amount * (decimal)comp.Percent.Value / 100m, 2, MidpointRounding.AwayFromZero);
                            var updated = new
                            {
                                w.ComponentId,
                                w.IsManual,
                                Amount = calc,
                                w.Component
                            };
                            working[working.FindIndex(x => x.ComponentId == w.ComponentId)] = updated;
                            byId[w.ComponentId] = updated;
                        }
                    }
                }
                var grossAmount = working.FirstOrDefault(x => x.Component.ComponentName == "Gross Salary")?.Amount ?? 0m;
                
                var addTotal = working.Where(x => x.Component.IsAdd && !x.Component.IsNet).Sum(x => x.Amount);
                var dedTotal = working.Where(x => x.Component.IsDeduct && !x.Component.IsNet).Sum(x => x.Amount);
                var netValue = Math.Round(
                    working.Where(x => x.Component.IsAdd && !x.Component.IsNet).Sum(x => x.Amount)
                  - working.Where(x => x.Component.IsDeduct && !x.Component.IsNet).Sum(x => x.Amount),
                  2, MidpointRounding.AwayFromZero);


                var newItems = working.Select(w =>
                {
                    var amount = w.Component.IsNet ? netValue : w.Amount;
                    return new SalaryRevisionItem
                    {
                        ComponentId = w.ComponentId,
                        ComponentName = w.Component.ComponentName,
                        Amount = amount,
                        IsManual = w.IsManual
                    };
                }).ToList();

                // ---- 7) UPSERT: Update existing revision if present; otherwise create ----
                var existingRev = await _db.SalaryRevisions
                    .Include(r => r.Items)
                    .FirstOrDefaultAsync(r =>
                           r.SchoolId == dto.SchoolId
                        && r.AssignmentId == assignmentId
                        && r.UserId == assignment.UserId);

                if (existingRev is null)
                {
                    // Create once (no duplicates)
                    var newRevision = new SalaryRevision
                    {
                        SchoolId = dto.SchoolId,
                        UserId = assignment.UserId,
                        AssignmentId = assignmentId,
                        GrossSalary = grossAmount,
                        EffectiveDate = DateTime.UtcNow,
                        Items = newItems
                    };

                    _db.SalaryRevisions.Add(newRevision);
                }
                else
                {
                    // Update header
                    existingRev.GrossSalary = grossAmount;
                    existingRev.EffectiveDate = DateTime.UtcNow;

                    // Replace items atomically
                    _db.SalaryRevisionItems.RemoveRange(existingRev.Items);
                    existingRev.Items = newItems;

                    _db.SalaryRevisions.Update(existingRev);
                }

                await _db.SaveChangesAsync();


                _logger.LogInformation("SalaryRevision.Update: upserted revision for assignment={AssignmentId}", assignmentId);

                return new()
                {
                    Success = true,
                    Data = true,
                    Message = "Salary revision updated",
                    StatusCode = "200"
                };

               
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryRevision Update failed: assignment={AssignmentId}", assignmentId);
                return new()
                {
                    Success = false,
                    Data = false,
                    Message = "Failed to update salary revision",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }




    }

}
