using HRMS.Entity.DTO.GeoFenceDTO;
using HRMS.Services.Common.Behaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;


public interface IGeoFenceService
{
    // ===== HOME (WFH) =====
    Task<Result<List<AssignableUserDto>>> ListHomeLocationUsersAsync(int schoolId, CancellationToken ct = default);
    Task<Result<HomeFenceDto>> SetHomeLocationAsync(SetHomeLocationRequest req, CancellationToken ct = default);
    Task<Result<HomeFenceDto>> SetHomeRadiusAsync(SetHomeRadiusRequest req, CancellationToken ct = default);
    Task<Result<bool>> DeleteHomeLocationAsync(Guid userId, Guid adminId, CancellationToken ct = default);
    Task<Result<HomeFenceDto>> GetHomeFenceAsync(Guid userId, CancellationToken ct = default);
    
    // ===== BRANCH (WFO) =====
    Task<Result<List<AssignableUserDto>>> ListActiveUsersWithBranchAsync(int schoolId, CancellationToken ct = default);
    Task<Result<BranchFenceDto>> CreateBranchAsync(CreateBranchLocationRequest req, CancellationToken ct = default);
    Task<Result<BranchFenceDto>> UpdateBranchAsync(int id, UpdateBranchLocationRequest req, CancellationToken ct = default);
    Task<Result<bool>> UnassignBranchAsync(UnassignBranchRequest req, CancellationToken ct = default);
    Task<Result<int>> UnassignAllFromBranchAsync(int branchId, int schoolId, Guid adminId, CancellationToken ct = default);
    Task<Result<bool>> DeleteBranchAsync(int id, int schoolId, Guid adminId, CancellationToken ct = default);
    Task<Result<List<BranchFenceDto>>> ListBranchesAsync(int schoolId, Guid adminId, CancellationToken ct = default);
    Task<Result<bool>> AssignBranchAsync(AssignBranchRequest req, CancellationToken ct = default);
    Task<Result<BranchFenceDto>> GetBranchByUserAsync(Guid userId, int schoolId, Guid adminId, CancellationToken ct = default);
}

