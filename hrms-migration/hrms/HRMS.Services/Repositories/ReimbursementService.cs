using HRMS.Entity.DTO.ReimbursementDTO;
using HRMS.Entity.DTO.UserDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;
using DtoStatus = HRMS.Entity.DTO.ReimbursementDTO.ReimbursementStatus;
using ModelStatus = HRMS.Entity.Models.ReimbursementStatus;

namespace HRMS.Services.Repositories
{
    public class ReimbursementService : IReimbursementService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<ReimbursementService> _logger;
        private readonly IGenericUserClientRepository _userClient;

        // file rules
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".pdf", ".jpg", ".jpeg", ".png" };
        private const int MaxAttachments = 1;

        public ReimbursementService(
            ApplicationDbContext db,
            ILogger<ReimbursementService> logger,
            IGenericUserClientRepository userClient)
        {
            _db = db;
            _logger = logger;
            _userClient = userClient;
        }

        // ===== Mapping (Models -> DTOs) =====
        private static ReimbursementDto Map(Reimbursement e) => new()
        {
            Id = e.Id,
            UserId = e.UserId,
            EmployeeId = null,
            SchoolId = e.SchoolId,
            Component = e.Component,
            DeclaredAmount = e.DeclaredAmount,
            DocumentPath = e.DocumentPath,
            Comment = e.Comment,
            Status = (DtoStatus)(e.Status ?? ModelStatus.Pending),
            CreatedDate = e.CreatedDate,
            ApprovedBy = (e.Status == ModelStatus.Approved && e.ApprovedBy != Guid.Empty) ? e.ApprovedBy : (Guid?)null,
            RejectedBy = (e.Status == ModelStatus.Rejected && e.RejectedBy != Guid.Empty) ? e.RejectedBy : (Guid?)null,
            FirstName = null,
            MiddleName = null,
            LastName = null,
            WorkLocationId = null
        };

        private static List<Errors> ToErrors(params string[] messages) =>
            messages.Select(m => new Errors { ErrorMessage = m }).ToList();

        private static ReimbursementDto WithUser(ReimbursementDto dto, UserResponse? user)
        {
            if (user is null) return dto;

            dto.EmployeeId = user.employeeId;
            dto.FirstName = user.FirstName;
            dto.MiddleName = user.MiddleName;
            dto.LastName = user.LastName;
            dto.WorkLocationId = user.workLocationId;
            return dto;
        }
        private async Task<int> GetSchoolIdAsync(Guid userId)
        {
            var res = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
            if (res?.Success == true && res.Data != null) return res.Data.SchoolId ?? 0;
            return 0; // safe fallback
        }

        public async Task<Result<IEnumerable<ReimbursementDto>>> GetAllAsync(int schoolId)
        {
            try
            {
                var entities = await _db.Reimbursements
                    .AsNoTracking()
                    .OrderByDescending(x => x.CreatedDate)
                    .ToListAsync();

                var dtos = new List<ReimbursementDto>(entities.Count);
                foreach (var e in entities)
                {
                    var dto = Map(e);

                    // fetch user details for name + workLocationId
                    UserResponse? user = null;
                    try
                    {
                        var userRes = await _userClient.GetAsync<Result<UserResponse>>(
                            $"{ApiConstants.GetUserDetails}/{e.UserId}");
                        if (userRes?.Success == true) user = userRes.Data;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to fetch user details for {UserId}", e.UserId);
                    }

                    dtos.Add(WithUser(dto, user));
                }
                return new Result<IEnumerable<ReimbursementDto>>
                {
                    Success = true,
                    Data = dtos,
                    Message = "Reimbursements fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get reimbursements");
                return new Result<IEnumerable<ReimbursementDto>>
                {
                    Success = false,
                    Data = Array.Empty<ReimbursementDto>(),
                    Message = "Failed to get reimbursements",
                    StatusCode = "500",
                    Errors = ToErrors(ex.Message)
                };
            }
        }

        //public async Task<Result<ReimbursementDto?>> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
        //{
        //    try
        //    {
        //        var e = await _db.Reimbursements
        //            .AsNoTracking()
        //            .Where(x => x.UserId == userId)
        //            .OrderByDescending(x => x.CreatedDate)
        //            .ThenByDescending(x => x.Id)
        //            .FirstOrDefaultAsync(ct);

        //        if (e is null)
        //        {
        //            return new Result<ReimbursementDto?>
        //            {
        //                Success = false,
        //                Data = null,
        //                Message = "Reimbursement not found",
        //                StatusCode = "404"
        //            };
        //        }

        //        UserResponse? user = null;
        //        try
        //        {
        //            var userRes = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
        //            if (userRes?.Success == true) user = userRes.Data;
        //        }
        //        catch (Exception ex)
        //        {
        //            _logger.LogWarning(ex, "Failed to fetch user details for {UserId}", userId);
        //        }

        //        var dto = WithUser(Map(e), user);

        //        return new Result<ReimbursementDto?>
        //        {
        //            Success = true,
        //            Data = dto,
        //            Message = "Reimbursement fetched",
        //            StatusCode = "200"
        //        };
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, "Failed to get reimbursement by UserId {UserId}", userId);
        //        return new Result<ReimbursementDto?>
        //        {
        //            Success = false,
        //            Data = null,
        //            Message = "Failed to fetch reimbursement",
        //            StatusCode = "500",
        //            Errors = ToErrors(ex.Message)
        //        };
        //    }
        //}

        // NEW: all records for the user
        public async Task<Result<IEnumerable<ReimbursementDto>>> GetAllByUserIdAsync(Guid userId, CancellationToken ct = default)
        {
            _logger.LogInformation("Reimbursement.GetAllByUserId: user={UserId}, school={SchoolId}", userId);

            try
            {
                var entities = await _db.Reimbursements
                    .AsNoTracking()
                    .Where(x => x.UserId == userId)
                    .OrderByDescending(x => x.CreatedDate)
                    .ThenByDescending(x => x.Id)
                    .ToListAsync(ct);

                if (entities.Count == 0)
                {
                    return new Result<IEnumerable<ReimbursementDto>>
                    {
                        Success = true,
                        Data = Array.Empty<ReimbursementDto>(),
                        Message = "No reimbursements found for this user",
                        StatusCode = "200"
                    };
                }

                UserResponse? user = null;
                try
                {
                    var userRes = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{userId}");
                    if (userRes?.Success == true) user = userRes.Data;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Reimbursement.GetAllByUserId: failed to fetch SMS user for {UserId}", userId);
                }

                var list = entities.Select(e => WithUser(Map(e), user)).ToList();

                return new Result<IEnumerable<ReimbursementDto>>
                {
                    Success = true,
                    Data = list,
                    Message = "Reimbursements fetched",
                    StatusCode = "200"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reimbursement.GetAllByUserId failed: user={UserId}, school={SchoolId}", userId);
                return new Result<IEnumerable<ReimbursementDto>>
                {
                    Success = false,
                    Data = null,
                    Message = "Failed to fetch reimbursements",
                    StatusCode = "500",
                    Errors = ToErrors(ex.Message)
                };
            }
        }


        public async Task<Result<ReimbursementDto>> CreateAsync(ReimbursementCreateDto dto, CancellationToken ct = default)
        {
            _logger.LogInformation("Reimbursement.Create requested for user {UserId}", dto.UserId);

            var expectedSchoolId = await GetSchoolIdAsync(dto.UserId);

            if (dto.UserId == Guid.Empty)
                return Fail<ReimbursementDto>("userId is required.", "422");

            if (string.IsNullOrWhiteSpace(dto.Component))
                return Fail<ReimbursementDto>("Component is required.", "422");

            if (dto.DeclaredAmount <= 0)
                return Fail<ReimbursementDto>("Amount must be a positive value.", "422");

            if (string.IsNullOrWhiteSpace(dto.Comment))
                return Fail<ReimbursementDto>("Comment is required.", "422");

            // 2) Validate attachments (count + types)
            var files = dto.Files ?? new List<IFormFile>();
            if (files.Count == 0)
                return Fail<ReimbursementDto>("At least one file is required.", "422");

            if (files.Count > MaxAttachments)
                return Fail<ReimbursementDto>($"You can upload at most {MaxAttachments} files.", "422");


            var schoolId = await GetSchoolIdAsync(dto.UserId);
            if (schoolId <= 0)
                return Fail<ReimbursementDto>("Could not resolve SchoolId for this user.", "404");

            foreach (var f in files)
            {
                var ext = Path.GetExtension(f.FileName);
                if (!AllowedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
                    return Fail<ReimbursementDto>($"File type '{ext}' is not supported. Allowed: {string.Join(", ", AllowedExtensions)}", "422");
            }


            // 3) Validate user exists in SMS
            try
            {
                var existsRes = await _userClient.GetAsync<Result<bool>>($"{ApiConstants.CheckUserExists}/{dto.UserId}");
                if (existsRes is null || !existsRes.Success || !existsRes.Data)
                    return Fail<ReimbursementDto>("Invalid user. Only SMS users can create reimbursement.", "404");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reimbursement.Create: failed to verify user in SMS");
                return Fail<ReimbursementDto>("Failed to verify user in SMS.", "502", ex.Message);
            }

            string? storedPath = null;
            if (files.Count > 0)
            {
                // Example: save only first file path (adjust to your storage code)
                var first = files[0];
                var fileName = $"{Guid.NewGuid()}{Path.GetExtension(first.FileName)}";
                var physical = Path.Combine("wwwroot", "reimbursements", fileName);
                Directory.CreateDirectory(Path.GetDirectoryName(physical)!);
                using (var fs = new FileStream(physical, FileMode.Create))
                    await first.CopyToAsync(fs, ct);

                storedPath = $"/reimbursements/{fileName}";
            }

            try
            {
                var entity = new Reimbursement
                {
                    UserId = dto.UserId,
                    SchoolId = schoolId,
                    Component = dto.Component.Trim(),
                    DeclaredAmount = dto.DeclaredAmount,
                    DocumentPath = storedPath,
                    Comment = dto.Comment.Trim(),
                    Status = ModelStatus.Pending,
                    CreatedDate = DateTime.UtcNow
                };

                _db.Reimbursements.Add(entity);
                await _db.SaveChangesAsync(ct);

                _logger.LogInformation("Reimbursement.Create success. Id={Id}", entity.Id);
                return new Result<ReimbursementDto>
                {
                    Success = true,
                    Data = Map(entity),
                    Message = "Reimbursement created",
                    StatusCode = "201"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reimbursement.Create failed");
                return Fail<ReimbursementDto>("Failed to create reimbursement", "500", ex.Message);
            }
        }

        public async Task<Result<ReimbursementDto>> ApproveAsync(int id, ReimbursementApproveRequest dto, CancellationToken ct = default)
        {
            _logger.LogInformation("Reimbursement.Approve: id={Id}, admin={AdminId}, school={SchoolId}", id, dto.AdminId, dto.SchoolId);

            var adminOk = await IsHrmsAdminAsync(dto.AdminId);
            if (!adminOk.Success) return adminOk;


            try
            {
                var e = await _db.Reimbursements.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == dto.SchoolId, ct);
                if (e is null) return Fail<ReimbursementDto>("Reimbursement not found for this school", "404");
                if (e.Status == ModelStatus.Approved) return Fail<ReimbursementDto>("Already approved", "409");
                if (e.Status == ModelStatus.Rejected) return Fail<ReimbursementDto>("Already rejected", "409");

                e.Status = ModelStatus.Approved;
                e.ApprovedBy = dto.AdminId;
                await _db.SaveChangesAsync(ct);

                return new Result<ReimbursementDto> { Success = true, Data = Map(e), Message = "Reimbursement approved", StatusCode = "200" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reimbursement.Approve failed: {Id}", id);
                return Fail<ReimbursementDto>("Error approving reimbursement", "500", ex.Message);
            }
        }

        public async Task<Result<ReimbursementDto>> RejectAsync(int id, ReimbursementRejectRequest dto, CancellationToken ct = default)
        {
            _logger.LogInformation("Reimbursement.Reject: id={Id}, admin={AdminId}, school={SchoolId}", id, dto.AdminId, dto.SchoolId);

            var adminOk = await IsHrmsAdminAsync(dto.AdminId);
            if (!adminOk.Success) return adminOk;

            try
            {
                var e = await _db.Reimbursements.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == dto.SchoolId, ct);
                if (e is null) return Fail<ReimbursementDto>("Reimbursement not found for this school", "404");
                if (e.Status == ModelStatus.Rejected) return Fail<ReimbursementDto>("Already rejected", "409");
                if (e.Status == ModelStatus.Approved) return Fail<ReimbursementDto>("Already approved", "409");

                e.Status = ModelStatus.Rejected;
                e.RejectedBy = dto.AdminId;
                await _db.SaveChangesAsync(ct);

                return new Result<ReimbursementDto> { Success = true, Data = Map(e), Message = "Reimbursement rejected", StatusCode = "200" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reimbursement.Reject failed: {Id}", id);
                return Fail<ReimbursementDto>("Error rejecting reimbursement", "500", ex.Message);
            }
        }

        public async Task<Result<ReimbursementDto>> SetPendingAsync(int id, ReimbursementPendingRequest dto, CancellationToken ct = default)
        {
            _logger.LogInformation("Reimbursement.SetPending: id={Id}, admin={AdminId}, school={SchoolId}", id, dto.AdminId, dto.SchoolId);

            var adminOk = await IsHrmsAdminAsync(dto.AdminId);
            if (!adminOk.Success) return adminOk;

            try
            {
                var e = await _db.Reimbursements.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == dto.SchoolId, ct);
                if (e is null) return Fail<ReimbursementDto>("Reimbursement not found for this school", "404");
                if (e.Status == ModelStatus.Pending) return Fail<ReimbursementDto>("Already in Pending status", "409");

                e.Status = ModelStatus.Pending;
                e.ApprovedBy = Guid.Empty;
                e.RejectedBy = Guid.Empty;
                await _db.SaveChangesAsync(ct);

                return new Result<ReimbursementDto> { Success = true, Data = Map(e), Message = "Reimbursement set to Pending", StatusCode = "200" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reimbursement.SetPending failed: {Id}", id);
                return Fail<ReimbursementDto>("Error setting reimbursement to Pending", "500", ex.Message);
            }
        }

        public async Task<Result<bool>> DeleteAsync(int id, int schoolId, CancellationToken ct = default)
        {
            try
            {
                var e = await _db.Reimbursements.FirstOrDefaultAsync(x => x.Id == id && x.SchoolId == schoolId, ct);
                if (e is null)
                    return new Result<bool> { Success = false, Data = false, Message = "Not found for this school", StatusCode = "404" };

                _db.Reimbursements.Remove(e);
                await _db.SaveChangesAsync(ct);

                return new Result<bool> { Success = true, Data = true, Message = "Deleted", StatusCode = "200" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reimbursement.Delete failed: {Id}", id);
                return new Result<bool>
                {
                    Success = false,
                    Data = false,
                    Message = "Error deleting reimbursement",
                    StatusCode = "500",
                    Errors = new List<Errors> { new() { ErrorMessage = ex.Message } }
                };
            }
        }

        private async Task<Result<ReimbursementDto>> IsHrmsAdminAsync(Guid adminId)
        {
            if (adminId == Guid.Empty)
                return Fail<ReimbursementDto>("adminId is required", "422");
            try
            {
                var res = await _userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{adminId}");
                if (res is null || !res.Success || res.Data is null)
                    return Fail<ReimbursementDto>("Admin user not found in SMS.", "404");
 
                var roles = res.Data.Roles ?? new List<string>();
                var isAdmin = roles.Any(r => string.Equals(r, "hrms_admin", StringComparison.OrdinalIgnoreCase));
                if (!isAdmin)
                    return Fail<ReimbursementDto>("Only hrms_admin can approve/reject reimbursement.", "403");

                return new Result<ReimbursementDto> { Success = true, StatusCode = "200", Message = "ok" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to verify admin in SMS");
                return Fail<ReimbursementDto>("Failed to verify admin in SMS.", "502", ex.Message);
            }
        }
        private static Result<T> Fail<T>(string msg, string code, string? detail = null)
            => new()
            {
                Success = false,
                Message = msg,
                StatusCode = code,
                Errors = string.IsNullOrWhiteSpace(detail) ? null : new List<Errors> { new() { ErrorMessage = detail } }
            };
    }
}
