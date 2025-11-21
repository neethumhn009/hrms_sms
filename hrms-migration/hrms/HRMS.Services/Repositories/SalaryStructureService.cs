using HRMS.Entity.DTO.SalaryStructureDTO;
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
    public class SalaryStructureService : ISalaryStructureService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<SalaryStructureService> _logger;
        private readonly IGenericUserClientRepository _userClient;

        public SalaryStructureService(ApplicationDbContext db,
                                      ILogger<SalaryStructureService> logger,
                                      IGenericUserClientRepository userClient)
        {
            _db = db;
            _logger = logger;
            _userClient = userClient;
        }

        private static List<Errors> ToErrors(params string[] msgs)
            => msgs.Select(m => new Errors { ErrorMessage = m }).ToList();

        private static SalaryStructureDto Map(SalaryStructure s) => new()
        {
            Id = s.Id,
            AdminId = s.AdminId,
            SchoolId = s.SchoolId,
            Name = s.Name,
            Description = s.Description,
            CreatedAt = s.CreatedAt,
            Items = s.Items.Select(i => new SalaryStructureItemDto
            {
                Id = i.Id,
                ComponentId = i.ComponentId,
                ComponentName = i.Component?.ComponentName,
                Amount = i.Amount,
                IsManual = i.IsManual
            }).ToList()
        };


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


        private async Task<decimal> RecomputeNetAndUpsertAsync(int structureId)
        {
            // Load items with component flags
            var structure = await _db.SalaryStructures
                .AsNoTracking()
                .FirstAsync(s => s.Id == structureId);

            var items = await _db.SalaryStructureItems
                .Include(i => i.Component)
                .Where(i => i.StructureId == structureId)
                .ToListAsync();

            // Find Net component for this school
            var netComp = await _db.SalaryComponents
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.SchoolId == structure.SchoolId && c.IsNet);
            if (netComp is null)
                throw new InvalidOperationException("Net Salary component missing for this school.");

            // Compute totals
            var addTotal = items.Where(i => i.Component != null && i.Component.IsAdd).Sum(i => i.Amount);
            var deductTotal = items.Where(i => i.Component != null && i.Component.IsDeduct).Sum(i => i.Amount);
            var netAmount = Math.Round(addTotal - deductTotal, 2, MidpointRounding.AwayFromZero);

            // Upsert Net item
            var netItem = await _db.SalaryStructureItems
                .FirstOrDefaultAsync(i => i.StructureId == structureId && i.ComponentId == netComp.Id);

            if (netItem is null)
            {
                netItem = new SalaryStructureItem
                {
                    StructureId = structureId,
                    ComponentId = netComp.Id,
                    Amount = netAmount,
                    IsManual = false
                };
                _db.SalaryStructureItems.Add(netItem);
            }
            else
            {
                netItem.Amount = netAmount;
                netItem.IsManual = false;
            }

            await _db.SaveChangesAsync();
            return netAmount;
        }

        public async Task<Result<SalaryStructureDto>> CreateAsync(SalaryStructureCreateDto dto)
        {
            _logger.LogInformation("SalaryStructure.Create: admin={AdminId}, school={SchoolId}, name={Name}",
                dto.AdminId, dto.SchoolId, dto.Name);

            // ---------- guards ----------
            if (dto.SchoolId <= 0)
                return new() { Success = false, Message = "schoolId is required.", StatusCode = "422", Errors = ToErrors("schoolId must be > 0") };
            if (dto.AdminId is null || dto.AdminId == Guid.Empty)
                return new() { Success = false, Message = "adminId is required.", StatusCode = "422", Errors = ToErrors("adminId must be a non-empty GUID") };

            // Only hrms_admin can create, and must be valid for this school
            var check = await AssertHrmsAdminAsync(dto.AdminId.Value, dto.SchoolId);
            if (!check.Ok)
                return new() { Success = false, Message = check.Message, StatusCode = "403", Errors = ToErrors(check.Message) };

            // Duplicate components in payload?
            var requestedIds = dto.Items.Select(x => x.ComponentId).ToList();
            if (requestedIds.Distinct().Count() != requestedIds.Count)
                return new() { Success = false, Message = "Duplicate components are not allowed in a salary structure.", StatusCode = "422", Errors = ToErrors("Duplicate component ids") };

            try
            {
                // Load components (need IsAdd/IsDeduct/IsNet/SchoolId/Percent/Parent)
                var comps = await _db.SalaryComponents
                    .AsNoTracking()
                    .Where(c => requestedIds.Contains(c.Id) || (c.IsNet && c.SchoolId == dto.SchoolId))
                    .ToListAsync();

                // Must all exist and belong to same school
                var requestedComps = comps.Where(c => requestedIds.Contains(c.Id)).ToList();
                if (requestedComps.Count != requestedIds.Count)
                    return new() { Success = false, Message = "One or more component IDs are invalid.", StatusCode = "422", Errors = ToErrors("Invalid component id(s)") };

                if (requestedComps.Any(c => c.SchoolId != dto.SchoolId))
                    return new() { Success = false, Message = "All components must belong to the same school.", StatusCode = "403", Errors = ToErrors("Cross-school components not allowed") };

                // Ensure Net component exists for this school
                var netComp = comps.FirstOrDefault(c => c.IsNet && c.SchoolId == dto.SchoolId);
                if (netComp is null)
                    return new() { Success = false, Message = "Net Salary component missing for this school.", StatusCode = "500", Errors = ToErrors("IsNet component not found") };

                // Build lookups for percent resolver
                var compById = requestedComps.ToDictionary(c => c.Id);
                var manualAmounts = dto.Items.Where(i => i.Amount.HasValue)
                                             .ToDictionary(i => i.ComponentId, i => i.Amount!.Value);
                var allItemIds = requestedIds.ToHashSet();

                var resolved = new Dictionary<int, (decimal amount, bool isManual)>();
                var visiting = new HashSet<int>();

                decimal ResolveAmount(int compId)
                {
                    if (resolved.TryGetValue(compId, out var r)) return r.amount;
                    if (!compById.TryGetValue(compId, out var comp))
                        throw new ArgumentException($"Component {compId} not found.");

                    if (visiting.Contains(compId))
                        throw new InvalidOperationException("Cycle detected in component parent relationships.");

                    visiting.Add(compId);

                    // If admin provided a value -> manual
                    if (manualAmounts.TryGetValue(compId, out var manual))
                    {
                        resolved[compId] = (manual, true);
                        visiting.Remove(compId);
                        return manual;
                    }

                    // Auto-derived from parent x percent
                    if (comp.ParentComponentNameId is null || comp.Percent is null)
                        throw new ArgumentException($"Component {comp.ComponentName ?? compId.ToString()} cannot be auto-calculated. Provide an amount or include a valid parent with percent.");

                    var parentId = comp.ParentComponentNameId.Value;
                    if (!allItemIds.Contains(parentId))
                        throw new ArgumentException($"Parent component (ID {parentId}) for {comp.ComponentName ?? compId.ToString()} is not included.");

                    var parentAmount = ResolveAmount(parentId);
                    var amount = Math.Round(parentAmount * (decimal)comp.Percent.Value / 100m, 2, MidpointRounding.AwayFromZero);

                    resolved[compId] = (amount, false);
                    visiting.Remove(compId);
                    return amount;
                }
                dto.Name = dto.Name?.Trim();
                var nameOk = !string.IsNullOrWhiteSpace(dto.Name) &&
                             System.Text.RegularExpressions.Regex.IsMatch(
                                 dto.Name,
                                 @"^(?=.{1,100}$)(?=.*[A-Za-z])[A-Za-z0-9]+(?:[ -][A-Za-z0-9]+)*$");

                if (!nameOk)
                    return new()
                    {
                        Success = false,
                        Message = "Invalid name. Use letters/numbers with single spaces or hyphens, must include at least one letter.",
                        StatusCode = "422",
                        Errors = ToErrors("Invalid Salary Structure name format")
                    };

                if (dto.Items is null || dto.Items.Count == 0)
                    return new() { Success = false, Message = "Items are required.", StatusCode = "422", Errors = ToErrors("No items provided") };

                if (dto.Items.Any(i => i.Amount.HasValue && i.Amount.Value < 0))
                    return new()
                    {
                        Success = false,
                        Message = "Amount cannot be negative.",
                        StatusCode = "422",
                        Errors = ToErrors("Negative amount detected")
                    };

                // Resolve amounts for all requested items
                foreach (var id in requestedIds) _ = ResolveAmount(id);

                // ---------- Net Salary calculation (flag based) ----------
                var addTotal = requestedComps
                    .Where(c => c.IsAdd && resolved.ContainsKey(c.Id))
                    .Sum(c => resolved[c.Id].amount);

                var deductTotal = requestedComps
                    .Where(c => c.IsDeduct && resolved.ContainsKey(c.Id))
                    .Sum(c => resolved[c.Id].amount);

                var netAmount = Math.Round(addTotal - deductTotal, 2, MidpointRounding.AwayFromZero);

                using var tx = await _db.Database.BeginTransactionAsync();

                var entity = new SalaryStructure
                {
                    AdminId = dto.AdminId,
                    SchoolId = dto.SchoolId,     // ✅ save scope
                    Name = dto.Name.Trim(),
                    Description = dto.Description,
                    CreatedAt = DateTime.UtcNow
                };
                _db.SalaryStructures.Add(entity);
                await _db.SaveChangesAsync();

                // Persist items for requested components
                var items = resolved.Select(kv => new SalaryStructureItem
                {
                    StructureId = entity.Id,
                    ComponentId = kv.Key,
                    Amount = kv.Value.amount,
                    IsManual = kv.Value.isManual
                }).ToList();

                // Also persist Net Salary item
                items.Add(new SalaryStructureItem
                {
                    StructureId = entity.Id,
                    ComponentId = netComp.Id,
                    Amount = netAmount,
                    IsManual = false
                });

                _db.SalaryStructureItems.AddRange(items);
                await _db.SaveChangesAsync();

                await tx.CommitAsync();

                entity = await _db.SalaryStructures
                    .Include(s => s.Items).ThenInclude(i => i.Component)
                    .FirstAsync(s => s.Id == entity.Id);

                _logger.LogInformation("SalaryStructure.Create success: id={Id}, name={Name}, net={Net}",
                    entity.Id, entity.Name, netAmount);

                return new()
                {
                    Success = true,
                    Data = Map(entity),
                    Message = "Salary structure created",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryStructure.Create failed: admin={AdminId}, school={SchoolId}", dto.AdminId, dto.SchoolId);
                return new()
                {
                    Success = false,
                    Message = "Failed to create salary structure.",
                    StatusCode = "500",
                    Errors = ToErrors(ex.Message)
                };
            }
        }

        public async Task<Result<IEnumerable<SalaryStructureDto>>> GetBySchoolAsync( int schoolId)
        {
            _logger.LogInformation("SalaryStructure.GetBySchool:", schoolId);

             if (schoolId <= 0)
                return new() { Success = false, Data = Enumerable.Empty<SalaryStructureDto>(), Message = "schoolId is required.", StatusCode = "422", Errors = ToErrors("schoolId must be > 0") };

            try
            {
                var list = await _db.SalaryStructures
                    .Include(s => s.Items).ThenInclude(i => i.Component)
                    .Where(s =>s.SchoolId == schoolId)
                    .OrderByDescending(s => s.CreatedAt)
                    .ToListAsync();

                return new()
                {
                    Success = true,
                    Data = list.Select(Map),
                    Message = "Salary structures fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryStructure.GetBySchool failed:", schoolId);
                return new() { Success = false, Data = Enumerable.Empty<SalaryStructureDto>(), Message = "Failed to fetch salary structures", StatusCode = "500", Errors = ToErrors(ex.Message) };
            }
        }


        //public async Task<Result<SalaryStructureDto?>> UpdateHeaderAsync(int id, SalaryStructureUpdateDto dto)
        //{
        //    _logger.LogInformation("SalaryStructure.UpdateHeader: id={Id}, admin={AdminId}, school={SchoolId}", id, dto.AdminId, dto.SchoolId);
        //    try
        //    {
        //        var s = await _db.SalaryStructures
        //            .Include(x => x.Items)
        //            .FirstOrDefaultAsync(x => x.Id == id);

        //        if (s is null)
        //            return new() { Success = false, Data = null, Message = "Salary structure not found", StatusCode = "404" };

        //        // Enforce same-school edits & hrms_admin
        //        var schoolId = dto.SchoolId ?? s.SchoolId;
        //        if (schoolId != s.SchoolId)
        //            return new() { Success = false, Data = null, Message = "Mismatched SchoolId.", StatusCode = "403", Errors = ToErrors("Structure belongs to a different school") };

        //        if (dto.AdminId == null || dto.AdminId == Guid.Empty)
        //            return new() { Success = false, Data = null, Message = "adminId is required.", StatusCode = "422", Errors = ToErrors("adminId must be a non-empty GUID") };

        //        var check = await AssertHrmsAdminAsync(dto.AdminId.Value, s.SchoolId);
        //        if (!check.Ok)
        //            return new() { Success = false, Data = null, Message = check.Message, StatusCode = "403", Errors = ToErrors(check.Message) };

        //        // Update header fields
        //        if (!string.IsNullOrWhiteSpace(dto.Name)) s.Name = dto.Name.Trim();
        //        if (dto.Description is not null) s.Description = dto.Description;

        //        await _db.SaveChangesAsync();

        //        // If caller sent a full replacement Items set, replace and recompute net
        //        if (dto.Name is not null)
        //        {
        //            var newName = dto.Name.Trim();
        //            var nameOk = !string.IsNullOrWhiteSpace(newName) &&
        //                         System.Text.RegularExpressions.Regex.IsMatch(
        //                             newName,
        //                             @"^(?=.{1,100}$)(?=.*[A-Za-z])[A-Za-z0-9]+(?:[ -][A-Za-z0-9]+)*$");

        //            if (!nameOk)
        //                return new()
        //                {
        //                    Success = false,
        //                    Data = null,
        //                    Message = "Invalid name. Use letters/numbers with single spaces or hyphens, must include at least one letter.",
        //                    StatusCode = "422",
        //                    Errors = ToErrors("Invalid Salary Structure name format")
        //                };

        //            s.Name = newName;

        //            if (dto.Items is not null && dto.Items.Count > 0)
        //            {
        //                if (dto.Items.Any(i => i.Amount.HasValue && i.Amount.Value < 0))
        //                    return new()
        //                    {
        //                        Success = false,
        //                        Data = null,
        //                        Message = "Amount cannot be negative.",
        //                        StatusCode = "422",
        //                        Errors = ToErrors("Negative amount detected")
        //                    };
        //            }
        //                var compIdsToKeep = new HashSet<int>();
        //            var items = await _db.SalaryStructureItems.Where(i => i.StructureId == s.Id).ToListAsync();
        //            var components = await _db.SalaryComponents.AsNoTracking()
        //                                .Where(c => c.SchoolId == s.SchoolId)
        //                                .ToListAsync();
        //            var netComp = components.FirstOrDefault(c => c.IsNet);
        //            if (netComp is null)
        //                return new() { Success = false, Data = null, Message = "Net Salary component missing.", StatusCode = "500", Errors = ToErrors("IsNet not found") };

        //            // delete all items except Net; (we’ll re-add from dto and then upsert net)
        //            var toRemove = items.Where(i => i.ComponentId != netComp.Id).ToList();
        //            _db.SalaryStructureItems.RemoveRange(toRemove);
        //            await _db.SaveChangesAsync();

        //            // add the provided items (manual amounts)
        //            var compExists = components.ToDictionary(c => c.Id, c => c);
        //            foreach (var it in dto.Items)
        //            {
        //                if (!compExists.TryGetValue(it.ComponentId, out var comp) || comp.SchoolId != s.SchoolId)
        //                    return new() { Success = false, Data = null, Message = $"Invalid componentId {it.ComponentId} for this school.", StatusCode = "422", Errors = ToErrors("Invalid component") };

        //                _db.SalaryStructureItems.Add(new SalaryStructureItem
        //                {
        //                    StructureId = s.Id,
        //                    ComponentId = it.ComponentId,
        //                    Amount = it.Amount ?? 0m,
        //                    IsManual = it.Amount.HasValue
        //                });
        //            }

        //            await _db.SaveChangesAsync();
        //            await RecomputeNetAndUpsertAsync(s.Id);
        //        }

        //        var refreshed = await _db.SalaryStructures
        //            .Include(x => x.Items).ThenInclude(i => i.Component)
        //            .FirstAsync(x => x.Id == s.Id);

        //        _logger.LogInformation("SalaryStructure.UpdateHeader success: id={Id}", s.Id);

        //        return new()
        //        {
        //            Success = true,
        //            Data = Map(refreshed),
        //            Message = "Salary structure updated",
        //            StatusCode = "200"
        //        };
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, "SalaryStructure.UpdateHeader failed: id={Id}", id);
        //        return new() { Success = false, Data = null, Message = "Failed to update salary structure", StatusCode = "500", Errors = ToErrors(ex.Message) };
        //    }
        //}


        public async Task<Result<SalaryStructureDto?>> PatchAsync(int id, SalaryStructurePatchDto dto)
        {
            _logger.LogInformation("SalaryStructure.PATCH: id={Id}, admin={AdminId}, school={SchoolId}", id, dto.AdminId, dto.SchoolId);

            // ---------- guards ----------
            if (dto.AdminId == Guid.Empty)
                return new() { Success = false, Data = null, Message = "adminId is required.", StatusCode = "422" };
            if (dto.SchoolId <= 0)
                return new() { Success = false, Data = null, Message = "schoolId is required.", StatusCode = "422" };

            // load structure with current items
            var s = await _db.SalaryStructures
                .Include(x => x.Items)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (s is null)
                return new() { Success = false, Data = null, Message = "Salary structure not found", StatusCode = "404" };

            if (s.SchoolId != dto.SchoolId)
                return new() { Success = false, Data = null, Message = "Mismatched schoolId.", StatusCode = "403" };

            var check = await AssertHrmsAdminAsync(dto.AdminId, s.SchoolId);
            if (!check.Ok)
                return new() { Success = false, Data = null, Message = check.Message, StatusCode = "403" };

            // optional header edits
            if (dto.Name is not null)
            {
                var nm = dto.Name.Trim();
                var ok = !string.IsNullOrWhiteSpace(nm) &&
                         System.Text.RegularExpressions.Regex.IsMatch(
                              nm, @"^(?=.{1,100}$)(?=.*[A-Za-z])[A-Za-z0-9]+(?:[ -][A-Za-z0-9]+)*$");
                if (!ok)
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = "Invalid name. Use letters/numbers with single spaces or hyphens, must include at least one letter.",
                        StatusCode = "422"
                    };
                s.Name = nm;
            }
            if (dto.Description is not null) s.Description = dto.Description;

            // pull all components for this school (need flags, parent, percent)
            var allComps = await _db.SalaryComponents
                .AsNoTracking()
                .Where(c => c.SchoolId == s.SchoolId)
                .ToListAsync();

            var netComp = allComps.FirstOrDefault(c => c.IsNet);
            if (netComp is null)
                return new() { Success = false, Data = null, Message = "Net Salary component missing.", StatusCode = "500" };

            // Build the active component set for this structure (exclude Net)
            var existingItems = s.Items.ToDictionary(i => i.ComponentId, i => i);
            var existingNonNetIds = existingItems.Keys.Where(k => k != netComp.Id).ToHashSet();

            // --- NEW: detect "full replace" (user deleted all old items and added new ones) ---
            var incomingIds = (dto.Items is null)
                ? new HashSet<int>()
                : dto.Items.Select(x => x.ComponentId).ToHashSet();

            var isFullReplace = dto.Items is not null && existingNonNetIds.Count > 0 &&
                    !existingNonNetIds.Overlaps(incomingIds);

            if (isFullReplace)
            {
                // remove all existing non-Net items; Net will be upserted later
                var toRemove = s.Items.Where(i => i.ComponentId != netComp.Id).ToList();
                if (toRemove.Count > 0)
                {
                    _db.SalaryStructureItems.RemoveRange(toRemove);
                    await _db.SaveChangesAsync();

                    // refresh in-memory state for the rest of the logic
                    s = await _db.SalaryStructures
                        .Include(x => x.Items)
                        .FirstAsync(x => x.Id == s.Id);

                    existingItems = s.Items.ToDictionary(i => i.ComponentId, i => i);
                    existingNonNetIds.Clear(); // no non-Net items remain
                }
            }

            var activeIds = existingItems.Keys.Where(k => k != netComp.Id).ToHashSet();

            // Overlay PATCH items (add/replace amounts as MANUAL)
            var manualOverrides = new Dictionary<int, decimal>();
            if (dto.Items is not null && dto.Items.Count > 0)
            {
                foreach (var it in dto.Items)
                {
                    if (it.Amount < 0)
                        return new() { Success = false, Data = null, Message = "Amount cannot be negative.", StatusCode = "422" };

                    var comp = allComps.FirstOrDefault(c => c.Id == it.ComponentId);
                    if (comp is null)
                        return new() { Success = false, Data = null, Message = $"Invalid componentId {it.ComponentId}", StatusCode = "422" };

                    activeIds.Add(it.ComponentId);
                    manualOverrides[it.ComponentId] = it.Amount;
                }
            }

            // Build metadata for active components
            var compById = allComps
                .Where(c => activeIds.Contains(c.Id))
                .ToDictionary(c => c.Id, c => c);

            // Use the same resolver logic as CREATE
            var resolved = new Dictionary<int, (decimal amount, bool isManual)>();
            var visiting = new HashSet<int>();

            decimal ResolveAmount(int compId)
            {
                if (resolved.TryGetValue(compId, out var r)) return r.amount;

                if (!compById.TryGetValue(compId, out var comp))
                    throw new ArgumentException($"Component {compId} not found in structure.");

                if (visiting.Contains(compId))
                    throw new InvalidOperationException("Cycle detected in component parent relationships.");
                visiting.Add(compId);

                // 1) PATCH manual override wins
                if (manualOverrides.TryGetValue(compId, out var v))
                {
                    resolved[compId] = (v, true);
                    visiting.Remove(compId);
                    return v;
                }

                // 2) otherwise keep existing manual value, if present
                if (existingItems.TryGetValue(compId, out var ex) && ex.IsManual)
                {
                    resolved[compId] = (ex.Amount, true);
                    visiting.Remove(compId);
                    return ex.Amount;
                }

                // 3) derive by percent from parent (must be present)
                if (comp.ParentComponentNameId is null || comp.Percent is null)
                    throw new ArgumentException($"Component {comp.ComponentName ?? compId.ToString()} cannot be auto-calculated. Provide an amount or include a valid parent with percent.");

                var parentId = comp.ParentComponentNameId.Value;
                if (!activeIds.Contains(parentId))
                    throw new ArgumentException($"Parent component (ID {parentId}) for {comp.ComponentName ?? compId.ToString()} is missing in the structure.");

                var parentAmount = ResolveAmount(parentId);
                var amount = Math.Round(parentAmount * (decimal)comp.Percent.Value / 100m, 2, MidpointRounding.AwayFromZero);
                resolved[compId] = (amount, false);
                visiting.Remove(compId);
                return amount;
            }

            try
            {
                // Resolve all active components (exclude Net)
                foreach (var idComp in activeIds) _ = ResolveAmount(idComp);

                // compute totals like CREATE (exclude Net)
                var addTotal = activeIds
                    .Where(idComp => compById[idComp].IsAdd)
                    .Sum(idComp => resolved[idComp].amount);

                var dedTotal = activeIds
                    .Where(idComp => compById[idComp].IsDeduct)
                    .Sum(idComp => resolved[idComp].amount);

                var netAmount = Math.Round(addTotal - dedTotal, 2, MidpointRounding.AwayFromZero);

                using var tx = await _db.Database.BeginTransactionAsync();

                // Upsert each active component (non-Net)
                foreach (var compId in activeIds)
                {
                    var (amt, isManual) = resolved[compId];
                    if (existingItems.TryGetValue(compId, out var row))
                    {
                        row.Amount = amt;
                        row.IsManual = isManual;
                        _db.SalaryStructureItems.Update(row);
                    }
                    else
                    {
                        _db.SalaryStructureItems.Add(new SalaryStructureItem
                        {
                            StructureId = s.Id,
                            ComponentId = compId,
                            Amount = amt,
                            IsManual = isManual
                        });
                    }
                }

                // Upsert the Net item
                if (existingItems.TryGetValue(netComp.Id, out var netRow))
                {
                    netRow.Amount = netAmount;
                    netRow.IsManual = false;
                    _db.SalaryStructureItems.Update(netRow);
                }
                else
                {
                    _db.SalaryStructureItems.Add(new SalaryStructureItem
                    {
                        StructureId = s.Id,
                        ComponentId = netComp.Id,
                        Amount = netAmount,
                        IsManual = false
                    });
                }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();

                // reload with components for response
                var refreshed = await _db.SalaryStructures
                    .Include(x => x.Items).ThenInclude(i => i.Component)
                    .FirstAsync(x => x.Id == s.Id);

                _logger.LogInformation("SalaryStructure.PATCH success: id={Id}, net={Net}", s.Id, netAmount);

                return new()
                {
                    Success = true,
                    Data = Map(refreshed),
                    Message = "Salary structure updated",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryStructure.PATCH failed: id={Id}", id);
                return new()
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to update salary structure",
                    StatusCode = "500",
                    Errors = ToErrors(ex.Message)
                };
            }
        }



        public async Task<Result<SalaryStructureDto?>> AddItemsAsync(int id, IReadOnlyCollection<SalaryStructureItemCreateDto> items, int schoolId)
        {
            _logger.LogInformation("SalaryStructure.AddItems: structure={Id}, count={Count}, school={SchoolId}",
                id, items?.Count ?? 0, schoolId);

            if (schoolId <= 0)
                return new()
                {
                    Success = false,
                    Data = null,
                    Message = "schoolId is required.",
                    StatusCode = "422",
                    Errors = ToErrors("schoolId must be > 0")
                };

            if (items is null || items.Count == 0)
                return new()
                {
                    Success = false,
                    Data = null,
                    Message = "Items are required.",
                    StatusCode = "422",
                    Errors = ToErrors("No items provided")
                };
            if (items.Any(i => i.Amount.HasValue && i.Amount.Value < 0))
                return new()
                {
                    Success = false,
                    Data = null,
                    Message = "Amount cannot be negative.",
                    StatusCode = "422",
                    Errors = ToErrors("Negative amount detected")
                };

            try
            {
                var s = await _db.SalaryStructures
                    .FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == schoolId);

                if (s is null)
                    return new() { Success = false, Data = null, Message = "Salary structure not found for this school.", StatusCode = "404" };

                // Validate components belong to the same school and avoid duplicates within payload
                var compIds = items.Select(i => i.ComponentId).ToList();
                if (compIds.Distinct().Count() != compIds.Count)
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = "Duplicate components are not allowed.",
                        StatusCode = "422",
                        Errors = ToErrors("Duplicate component ids in payload")
                    };

                var comps = await _db.SalaryComponents.AsNoTracking()
                    .Where(c => c.SchoolId == schoolId && compIds.Contains(c.Id))
                    .ToListAsync();

                if (comps.Count != compIds.Count)
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = "One or more component IDs are invalid for this school.",
                        StatusCode = "422",
                        Errors = ToErrors("Invalid component(s)")
                    };

                // Prevent adding components that already exist on this structure
                var existing = await _db.SalaryStructureItems
                    .Where(i => i.StructureId == s.Id && compIds.Contains(i.ComponentId))
                    .Select(i => i.ComponentId)
                    .ToListAsync();

                if (existing.Any())
                    return new()
                    {
                        Success = false,
                        Data = null,
                        Message = "Structure already contains one or more of these components.",
                        StatusCode = "409",
                        Errors = ToErrors($"Existing component ids: {string.Join(",", existing)}")
                    };

                // Append items
                foreach (var it in items)
                {
                    _db.SalaryStructureItems.Add(new SalaryStructureItem
                    {
                        StructureId = s.Id,
                        ComponentId = it.ComponentId,
                        Amount = it.Amount ?? 0m,
                        IsManual = it.Amount.HasValue
                    });
                }

                await _db.SaveChangesAsync();

                // Recompute Net (SUM adds − SUM deducts) and upsert the Net item
                await RecomputeNetAndUpsertAsync(s.Id);

                var refreshed = await _db.SalaryStructures
                    .Include(x => x.Items).ThenInclude(i => i.Component)
                    .FirstAsync(x => x.Id == s.Id);

                _logger.LogInformation("SalaryStructure.AddItems success: structure={Id}, school={SchoolId}", id, schoolId);

                return new()
                {
                    Success = true,
                    Data = Map(refreshed),
                    Message = "Items added",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryStructure.AddItems failed: structure={Id}, school={SchoolId}", id, schoolId);
                return new()
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to add items to salary structure",
                    StatusCode = "500",
                    Errors = ToErrors(ex.Message)
                };
            }
        }


        //public async Task<Result<bool>> UpdateItemAmountAsync(int id, int itemId, decimal amount, int schoolId, Guid adminId)
        //{
        //    _logger.LogInformation("SalaryStructure.UpdateItemAmount: structure={Id}, item={ItemId}, amount={Amount}, school={SchoolId}, admin={AdminId}",
        //        id, itemId, amount, schoolId, adminId);

        //    if (schoolId <= 0)
        //        return new() { Success = false, Data = false, Message = "schoolId is required.", StatusCode = "422", Errors = ToErrors("schoolId must be > 0") };
        //    if (adminId == Guid.Empty)
        //        return new() { Success = false, Data = false, Message = "adminId is required.", StatusCode = "422", Errors = ToErrors("adminId must be a non-empty GUID") };

        //    if (amount < 0)
        //        return new()
        //        {
        //            Success = false,
        //            Data = false,
        //            Message = "Amount cannot be negative.",
        //            StatusCode = "422",
        //            Errors = ToErrors("Negative amount detected")
        //        };
        //    try
        //    {
        //        var s = await _db.SalaryStructures.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == schoolId);
        //        if (s is null)
        //            return new() { Success = false, Data = false, Message = "Salary structure not found for this school.", StatusCode = "404" };

        //        // Only hrms_admin on this school can edit
        //        var check = await AssertHrmsAdminAsync(adminId, schoolId);
        //        if (!check.Ok)
        //            return new() { Success = false, Data = false, Message = check.Message, StatusCode = "403", Errors = ToErrors(check.Message) };

        //        var item = await _db.SalaryStructureItems
        //            .Include(i => i.Component)
        //            .FirstOrDefaultAsync(i => i.Id == itemId && i.StructureId == id);

        //        if (item is null)
        //            return new() { Success = false, Data = false, Message = "Item not found", StatusCode = "404" };

        //        // Block manual edits on Net item
        //        if (item.Component?.IsNet == true)
        //            return new() { Success = false, Data = false, Message = "Net Salary item cannot be edited manually.", StatusCode = "422", Errors = ToErrors("System-managed item") };

        //        item.Amount = amount;
        //        item.IsManual = true;
        //        await _db.SaveChangesAsync();

        //        await RecomputeNetAndUpsertAsync(id);

        //        _logger.LogInformation("SalaryStructure.UpdateItemAmount success: structure={Id}, item={ItemId}", id, itemId);
        //        return new() { Success = true, Data = true, Message = "Item amount updated", StatusCode = "200" };
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, "SalaryStructure.UpdateItemAmount failed: structure={Id}, item={ItemId}", id, itemId);
        //        return new() { Success = false, Data = false, Message = "Failed to update item amount", StatusCode = "500", Errors = ToErrors(ex.Message) };
        //    }
        //}



        public async Task<Result<bool>> RemoveItemAsync(int id, int itemId, int schoolId)
        {
            _logger.LogInformation("SalaryStructure.RemoveItem: structure={Id}, item={ItemId}, school={SchoolId}", id, itemId, schoolId);

            if (schoolId <= 0)
                return new() { Success = false, Data = false, Message = "schoolId is required.", StatusCode = "422", Errors = ToErrors("schoolId must be > 0") };

            try
            {
                var s = await _db.SalaryStructures.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == schoolId);
                if (s is null)
                    return new() { Success = false, Data = false, Message = "Salary structure not found for this school.", StatusCode = "404" };

                var item = await _db.SalaryStructureItems
                    .Include(i => i.Component)
                    .FirstOrDefaultAsync(i => i.Id == itemId && i.StructureId == id);

                if (item is null)
                    return new() { Success = false, Data = false, Message = "Item not found", StatusCode = "404" };

                if (item.Component?.IsNet == true)
                    return new() { Success = false, Data = false, Message = "Net Salary item cannot be removed.", StatusCode = "422", Errors = ToErrors("System-managed item") };

                _db.SalaryStructureItems.Remove(item);
                await _db.SaveChangesAsync();

                await RecomputeNetAndUpsertAsync(id);

                _logger.LogInformation("SalaryStructure.RemoveItem success: structure={Id}, item={ItemId}", id, itemId);
                return new() { Success = true, Data = true, Message = "Item removed", StatusCode = "200" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryStructure.RemoveItem failed: structure={Id}, item={ItemId}", id, itemId);
                return new() { Success = false, Data = false, Message = "Failed to remove item", StatusCode = "500", Errors = ToErrors(ex.Message) };
            }
        }


        public async Task<Result<bool>> DeleteAsync(int id, int schoolId)
        {
            _logger.LogInformation("SalaryStructure.Delete: id={Id}", id);

            try
            {
                var s = await _db.SalaryStructures
                    .Include(x => x.Items)
                    .FirstOrDefaultAsync(x => x.Id == id);

                if (s is null)
                    return new() { Success = false, Data = false, Message = "Salary structure not found", StatusCode = "404" };

                _db.SalaryStructureItems.RemoveRange(s.Items);
                _db.SalaryStructures.Remove(s);
                await _db.SaveChangesAsync();

                _logger.LogInformation("SalaryStructure.Delete success: id={Id}", id);

                return new() { Success = true, Data = true, Message = "Salary structure deleted", StatusCode = "200" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SalaryStructure.Delete failed: id={Id}", id);
                return new() { Success = false, Data = false, Message = "Failed to delete salary structure", StatusCode = "500", Errors = ToErrors(ex.Message) };
            }
        }

    }
}

