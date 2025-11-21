using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using HRMS.Entity.Models;

namespace HRMS.Entity.DTO
{
    public sealed record WorkWeekCellKey(
        // Allow both 0-based (0..4) and 1-based (1..5) values
        [Range(0,5)] int WeekNumber,
        // Allow both 0-based (0..6) and 1-based (1..7) values
        [Range(0,7)] int DayOfWeek);

    // IsHalfDay remains optional (nullable)
    public sealed record CreateWorkWeekDto(
        [Required, MaxLength(100)] string RuleName,
        string? Description,
        string? OffDayName,
        bool? IsHalfDay,

        List<WorkWeekCellKey>? OffCells,
        List<WorkWeekCellKey>? HalfCells,
        Guid? AdminId,
        [Required] int SchoolId// NEW
    );
}