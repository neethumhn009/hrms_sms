using HRMS.Entity.DTO;
using HRMS.Entity.DTO.AttendanceRuleDTO;
using HRMS.Entity.Models;
using HRMS.Services.Common.Behaviors;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Services.Interfaces
{
    public interface IAttendanceRuleRepository
    {
        Task<Result<IEnumerable<AttendanceRuleResponseDto>>> GetAllAsync(Guid adminId, int schoolId, int? filterSchoolId = null);
        Task<AttendanceRule> GetByIdAsync(int id);
        Task<Result<AttendanceRuleResponseDto>> AddAsync(AttendanceRuleRequestDto dto);
        Task<Result<AttendanceRuleResponseDto>> UpdateAsync(AttendanceRule entity, Guid adminId, int schoolId);
        Task<bool> DeleteAsync(int id);
        Task<IEnumerable<AssignAttendanceRule>> GetAssignedRulesAsync(int desigId);
        Task<IEnumerable<AssignAttendanceRule>> GetAssignedRulesAsync(Guid? userId, int? desigId);
        Task<AssignAttendanceRule> AssignRuleAsync(AssignAttendanceRule assignRule);
        Task<bool> RemoveAssignedRuleAsync(int id);
        //Task<BulkAssignAttendanceRuleResponseDto> BulkAssignRuleAsync(BulkAssignAttendanceRuleRequestDto request);
        Task<BulkAssignAttendanceRuleResponseDto> BulkAssignRuleAsync(
    BulkAssignAttendanceRuleRequestDto request);
        Task<BulkRemoveAssignmentResponseDto> BulkRemoveAssignmentAsync(BulkRemoveAssignmentRequestDto request);
        Task<List<AssignAttendanceRule>> GetExistingAssignmentsAsync(List<Guid> userIds, List<int> designationIds);

        // Enhanced assignment methods
        Task<(bool IsAssigned, int AssignmentCount, List<string> AssignedUserNames)> CheckRuleAssignmentAsync(int ruleId);
        Task<bool> ForceDeleteAsync(int id);
        
        // Enhanced rule retrieval methods
        Task<AssignAttendanceRule?> GetEffectiveAttendanceRuleForUserAsync(Guid userId);
        Task<IEnumerable<Guid>> GetUsersAffectedByRuleAsync(int attendanceRuleId);
        
        // 🔥 NEW: Enhanced assignment validation and management methods
        Task<AssignAttendanceRule> ReplaceUserAttendanceRuleAsync(Guid userId, int newAttendanceRuleId, DateTime? effectiveDate = null);
        Task<(bool CanAssign, string? ConflictMessage, List<AssignAttendanceRule> ExistingAssignments)> CheckUserAssignmentEligibilityAsync(Guid userId, int attendanceRuleId);
    }
}

