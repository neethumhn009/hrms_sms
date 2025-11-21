using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO
{
    // Multiple users assignment (for your checkbox scenario)
    public sealed record AssignWorkWeekToUsersDto(
        [Required] int WorkWeekRuleId,
        [Required] List<Guid> UserIds,
        [Required] DateTime EffectiveFrom,
        Guid? AdminId
    );

    // NEW: For bulk assignment with rule selection in UI
    public sealed record BulkAssignWorkWeekDto(
        [Required] List<Guid> SelectedUserIds,
        [Required] int SelectedRuleId,
        [Required] DateTime EffectiveFrom,
        Guid? AdminId,
        string? Notes
    );

    // Response DTO
    public sealed record AssignmentResponseDto(
        int Id,
        int WorkWeekRuleId,
        string? RuleName,
        Guid UserId,
        DateTime EffectiveFrom,
        DateTime CreatedAt
    );

    // NEW: Bulk assignment result
    public sealed record BulkAssignmentResultDto(
        int TotalSelected,
        int SuccessfulAssignments,
        int SkippedAssignments,
        List<string> Errors,
        string Message
    );

    // NEW: Employee info for UI display
    public sealed record EmployeeInfoDto(
        Guid UserId,
        string EmployeeId,
        string EmployeeName,
        string Department,
        string DesignationName,
        DateTime? CurrentEffectiveDate,
        string? CurrentRuleName
    );

    // For updating existing assignments
    public sealed record UpdateAssignWorkWeekDto(
        [Required] DateTime EffectiveFrom,  // New effective date
        Guid? AdminId,                      // Admin making the change
        int? NewWorkWeekRuleId              // Optional: New work week rule ID to assign
    );

    // NEW: For bulk updating assignments
    public sealed record BulkUpdateAssignWorkWeekDto(
        [Required] List<Guid> UserIds,
        [Required] int RuleId,
        [Required] DateTime NewEffectiveFrom,
        Guid? AdminId
    );

    // Response for bulk update
    public sealed record BulkUpdateResultDto(
        int TotalRequested,
        int UpdatedCount,
        int NotFoundCount,
        List<string> Errors,
        string Message
    );
}