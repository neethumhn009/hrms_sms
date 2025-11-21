
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.AssignSalaryStructureDTO
{

    public class BulkAssignSalaryStructureCreateDto
    {
        public List<AssignSalaryStructureCreateDto> Assignments { get; set; } = new();
    }

    public class BulkAssignErrorDto
    {
        public string ErrorMessage { get; set; } = string.Empty;
        public int ErrorCode { get; set; }
        public Guid? UserId { get; set; }
    }

    public class BulkAssignSalaryStructureResponseDto
    {
        public List<AssignSalaryStructureDto> SuccessAssignments { get; set; } = new();
        public List<BulkAssignErrorDto> FailedAssignments { get; set; } = new();
    }
    public class AssignSalaryStructureCreateDto
    {
        [Required(ErrorMessage = "UserId is required")]
        public Guid UserId { get; set; }

        [Required(ErrorMessage = "StructureId is required")]
        public int StructureId { get; set; }

        public Guid? AdminId { get; set; }

        [Required, Range(1, int.MaxValue, ErrorMessage = "SchoolId must be > 0")]
        public int SchoolId { get; set; }

        [Required(ErrorMessage = "EffectiveFrom is required")]
        public DateTime EffectiveFrom { get; set; } = DateTime.UtcNow.Date;
        public bool ClosePreviousActive { get; set; } = true;
    }

    public class AssignSalaryStructureDto
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public Guid? AdminId { get; set; }
        public int StructureId { get; set; }
        public string? StructureName { get; set; }
        public DateTime EffectiveFrom { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }

        public IEnumerable<AssignedStructureItemDto> Items { get; set; } = Array.Empty<AssignedStructureItemDto>();
        public string? EmployeeId { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public string? DepartmentName { get; set; }
    }
    public class AssignedStructureItemDto
    {
        public int ComponentId { get; set; }
        public string? ComponentName { get; set; }
        public decimal Amount { get; set; }
        public bool IsManual { get; set; }
    }
}
