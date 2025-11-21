using HRMS.Entity.Common.Enum;
using HRMS.Entity.DTO.CompOffDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.EntityFrameworkCore;

namespace HRMS.Services.Repositories
{
    public class CompOffService : ICompOffService
    {
        private readonly ApplicationDbContext _db;
        private readonly IGenericUserClientRepository _userClient;

        public CompOffService(ApplicationDbContext db, IGenericUserClientRepository userClient)
        {
            _db = db;
            _userClient = userClient;
        }

        private static CompOffDto MapBasic(CompOff e) => new()
        {
            Id = e.Id,
            UserId = e.UserId,
            Status = e.Status ?? CompOffStatus.Approved,
            PunchId = e.PunchId,
            PunchDate = e.Punch?.AttendanceDate.ToDateTime(TimeOnly.MinValue),
            PunchStatus = e.Punch?.Status?.ToString()
        };

        public async Task<Result<IEnumerable<CompOffDto>>> GetAllAsync(int schoolId, CancellationToken cancellationToken)
        {
            try
            {
                var list = await _db.CompOffs
                    .AsNoTracking()
                    .Include(x => x.Punch)
                    .OrderByDescending(x => x.Id)
                    .ToListAsync(cancellationToken);

                var result = new List<CompOffDto>();

                foreach (var compOff in list)
                {
                    var dto = new CompOffDto
                    {
                        Id = compOff.Id,
                        UserId = compOff.UserId,
                        Status = compOff.Status ?? CompOffStatus.Approved,
                        PunchId = compOff.PunchId,
                        PunchDate = compOff.Punch?.AttendanceDate.ToDateTime(TimeOnly.MinValue),
                        PunchStatus = compOff.Punch?.Status?.ToString()
                    };

                    // Fetch user details if UserId exists
                    if (compOff.UserId.HasValue)
                    {
                        var userRes = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{compOff.UserId.Value}");
                        if (userRes?.Success == true && userRes.Data != null)
                        {
                            dto.EmployeeId = userRes.Data.employeeId;
                            dto.FirstName = userRes.Data.FirstName;
                            dto.MiddleName = userRes.Data.MiddleName;
                            dto.LastName = userRes.Data.LastName;
                        }
                    }

                    result.Add(dto);
                }

                return new Result<IEnumerable<CompOffDto>>
                {
                    Success = true,
                    Data = result,
                    Message = "CompOffs retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                return new Result<IEnumerable<CompOffDto>>
                {
                    Success = false,
                    Message = $"Error retrieving CompOffs: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<IEnumerable<CompOffDto>>> GetByUserAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            try
            {
                var list = await _db.CompOffs
                    .AsNoTracking()
                    .Include(x => x.Punch)
                    .Where(x => x.UserId == userId)
                    .OrderByDescending(x => x.Id)
                    .ToListAsync(cancellationToken);

                var result = new List<CompOffDto>();

                foreach (var compOff in list)
                {
                    var dto = new CompOffDto
                    {
                        Id = compOff.Id,
                        UserId = compOff.UserId,
                        Status = compOff.Status ?? CompOffStatus.Approved,
                        PunchId = compOff.PunchId,
                        PunchDate = compOff.Punch?.AttendanceDate.ToDateTime(TimeOnly.MinValue),
                        PunchStatus = compOff.Punch?.Status?.ToString()
                    };

                    // Fetch user details if UserId exists
                    if (compOff.UserId.HasValue)
                    {
                        var userRes = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{compOff.UserId.Value}");
                        if (userRes?.Success == true && userRes.Data != null)
                        {
                            dto.EmployeeId = userRes.Data.employeeId;
                            dto.FirstName = userRes.Data.FirstName;
                            dto.MiddleName = userRes.Data.MiddleName;
                            dto.LastName = userRes.Data.LastName;
                        }
                    }

                    result.Add(dto);
                }

                return new Result<IEnumerable<CompOffDto>>
                {
                    Success = true,
                    Data = result,
                    Message = "User CompOffs retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                return new Result<IEnumerable<CompOffDto>>
                {
                    Success = false,
                    Message = $"Error retrieving CompOffs for user: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<CompOffDto?>> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            try
            {
                var e = await _db.CompOffs
                    .AsNoTracking()
                    .Include(x => x.Punch)
                    .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

                if (e is null)
                {
                    return new Result<CompOffDto?>
                    {
                        Success = true,
                        Data = null,
                        Message = "CompOff not found",
                        StatusCode = "404"
                    };
                }

                var dto = new CompOffDto
                {
                    Id = e.Id,
                    UserId = e.UserId,
                    Status = e.Status ?? CompOffStatus.Approved,
                    PunchId = e.PunchId,
                    PunchDate = e.Punch?.AttendanceDate.ToDateTime(TimeOnly.MinValue),
                    PunchStatus = e.Punch?.Status?.ToString()
                };

                // Fetch user details if UserId exists
                if (e.UserId.HasValue)
                {
                    var userRes = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{e.UserId.Value}");
                    if (userRes?.Success == true && userRes.Data != null)
                    {
                        dto.EmployeeId = userRes.Data.employeeId;
                        dto.FirstName = userRes.Data.FirstName;
                        dto.MiddleName = userRes.Data.MiddleName;
                        dto.LastName = userRes.Data.LastName;
                    }
                }

                return new Result<CompOffDto?>
                {
                    Success = true,
                    Data = dto,
                    Message = "CompOff retrieved successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                return new Result<CompOffDto?>
                {
                    Success = false,
                    Message = $"Error retrieving CompOff: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<CompOffDto>> ApproveOrRejectAsync(int Id, CompOffApproveDto dto, CancellationToken cancellationToken = default)
        {
            try
            {
                // Validate status
                if (!dto.Status.HasValue)
                {
                    return new Result<CompOffDto>
                    {
                        Success = false,
                        Message = "Status is required.",
                        StatusCode = "400"
                    };
                }

                // Validate PunchId exists
                var punchExists = await _db.Set<Punch>()
                    .AsNoTracking()
                    .AnyAsync(p => p.Id == dto.PunchId, cancellationToken);

                if (!punchExists)
                {
                    return new Result<CompOffDto>
                    {
                        Success = false,
                        Message = $"Invalid PunchId: {dto.PunchId} does not exist.",
                        StatusCode = "400"
                    };
                }

                // Retrieve CompOff with tracking for updates
                var compOff = await _db.CompOffs
                    .Include(co => co.Punch)
                    .Include(co => co.AssignRule)
                        .ThenInclude(ar => ar.RulesApplied)
                    .FirstOrDefaultAsync(co => co.Id == Id && co.PunchId == dto.PunchId && co.UserId == dto.UserId, cancellationToken);

                if (compOff == null)
                {
                    return new Result<CompOffDto>
                    {
                        Success = false,
                        Message = "CompOff not found or does not match the provided UserId and PunchId.",
                        StatusCode = "404"
                    };
                }

                // Check if already processed
                if (compOff.Status.HasValue && compOff.Status != CompOffStatus.Pending)
                {
                    return new Result<CompOffDto>
                    {
                        Success = false,
                        Message = $"CompOff has already been {compOff.Status.Value.ToString().ToLower()}.",
                        StatusCode = "400"
                    };
                }

                // Update CompOff status
                compOff.Status = dto.Status.Value;

                // Update credited leaves and assign rule if approved
                if (dto.Status.Value == CompOffStatus.Approved)
                {
                    if (compOff.AssignRuleId.HasValue && compOff.AssignRule != null)
                    {
                        // Manually load RulesApplied if it's null
                        if (compOff.AssignRule.RulesApplied == null && compOff.AssignRule.RuleId > 0)
                        {
                            compOff.AssignRule.RulesApplied = await _db.CompanyRules
                                .AsNoTracking()
                                .FirstOrDefaultAsync(cr => cr.Id == compOff.AssignRule.RuleId, cancellationToken);
                        }

                        var compensatoryPoints = compOff.AssignRule.RulesApplied?.CompensatoryPoint ?? 0.0m;

                        if (compensatoryPoints > 0)
                        {
                            compOff.AssignRule.CreditedLeave += compensatoryPoints;
                            compOff.CreditedLeaves = compensatoryPoints;
                        }
                    }
                }
                else if (dto.Status.Value == CompOffStatus.Rejected)
                {
                    compOff.CreditedLeaves = null;
                }

                await _db.SaveChangesAsync(cancellationToken);

                // Reload to get updated data
                await _db.Entry(compOff).ReloadAsync(cancellationToken);

                return new Result<CompOffDto>
                {
                    Success = true,
                    Data = MapBasic(compOff),
                    Message = $"CompOff {compOff.Status.Value.ToString().ToLower()} successfully.",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                return new Result<CompOffDto>
                {
                    Success = false,
                    Message = $"Error approving/rejecting CompOff: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<CompOffDto?>> UpdateAsync(int id, CompOffUpdateDto dto, CancellationToken cancellationToken = default)
        {
            try
            {
                var e = await _db.CompOffs.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
                if (e is null)
                {
                    return new Result<CompOffDto?>
                    {
                        Success = false,
                        Message = "CompOff not found",
                        StatusCode = "404"
                    };
                }

                if (dto.PunchId.HasValue)
                {
                    var punchExists = await _db.Set<Punch>().AsNoTracking().AnyAsync(p => p.Id == dto.PunchId.Value, cancellationToken);
                    if (!punchExists)
                    {
                        return new Result<CompOffDto?>
                        {
                            Success = false,
                            Message = $"Invalid PunchId: {dto.PunchId} does not exist.",
                            StatusCode = "400"
                        };
                    }
                    e.PunchId = dto.PunchId;
                }

                e.CreditedLeaves = dto.CreditedLeaves ?? e.CreditedLeaves;

                await _db.SaveChangesAsync(cancellationToken);

                e = await _db.CompOffs
                    .Include(x => x.Punch)
                    .FirstAsync(x => x.Id == id, cancellationToken);

                return new Result<CompOffDto?>
                {
                    Success = true,
                    Data = MapBasic(e),
                    Message = "CompOff updated successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                return new Result<CompOffDto?>
                {
                    Success = false,
                    Message = $"Error updating CompOff: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }

        public async Task<Result<bool>> DeleteAsync(int id, CancellationToken cancellationToken = default)
        {
            try
            {
                var e = await _db.CompOffs.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
                if (e is null)
                {
                    return new Result<bool>
                    {
                        Success = false,
                        Data = false,
                        Message = "CompOff not found",
                        StatusCode = "404"
                    };
                }

                _db.CompOffs.Remove(e);
                await _db.SaveChangesAsync(cancellationToken);

                return new Result<bool>
                {
                    Success = true,
                    Data = true,
                    Message = "CompOff deleted successfully",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = $"Error deleting CompOff: {ex.Message}",
                    StatusCode = "500"
                };
            }
        }
    }
}

