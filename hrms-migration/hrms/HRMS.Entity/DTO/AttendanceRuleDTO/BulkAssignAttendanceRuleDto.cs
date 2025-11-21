using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.AttendanceRuleDTO
{
    public class BulkAssignAttendanceRuleRequestDto
    {
        [Required]
        public int SchoolId { get; set; }

        [Required]
        public Guid AdminId { get; set; }

        [Required]
        public int AttendanceRuleId { get; set; }
        
        [Required]
        [MinLength(1, ErrorMessage = "At least one employee must be specified")]
        public List<BulkAssignmentTarget> Assignments { get; set; } = new();
        
        [Required]
        public DateTime EffectiveDate { get; set; }
        
        //public Guid? AssignedBy { get; set; }
        public string? Comments { get; set; }
    }

    public class BulkAssignmentTarget
    {
        public Guid? UserId { get; set; }
        public int? DesignationId { get; set; }
        
        // For bulk assignment by department
        public int? DepartmentId { get; set; }
    }

    public class BulkAssignAttendanceRuleResponseDto
    {
        public int TotalRequested { get; set; }
        public int SuccessfullyAssigned { get; set; }
        public int Failed { get; set; }
        public int Skipped { get; set; } // Already assigned
        public List<BulkAssignmentResult> Results { get; set; } = new();
        public DateTime ProcessedAt { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class BulkAssignmentResult
    {
        public Guid? UserId { get; set; }
        public int? DesignationId { get; set; }
        public int? DepartmentId { get; set; }
        public string? EmployeeName { get; set; }
        public string? DesignationName { get; set; }
        public string? DepartmentName { get; set; }
        public bool IsSuccessful { get; set; }
        public string? ErrorMessage { get; set; }
        public string Status { get; set; } = string.Empty; // "Assigned", "Skipped", "Failed"
        public int? AssignmentId { get; set; }
    }

    public class BulkRemoveAssignmentRequestDto
    {
        [Required]
        public int SchoolId { get; set; }

        [Required]
        public Guid AdminId { get; set; }

        [Required]
        [MinLength(1, ErrorMessage = "At least one assignment ID is required")]
        public List<int> AssignmentIds { get; set; } = new();

        public string? Reason { get; set; } // Optional: reason for removal
    }

    public class BulkRemoveAssignmentResponseDto
    {
        [Required]
        public int SchoolId { get; set; }
        [Required]
        public Guid AdminId { get; set; }
        public int TotalRequested { get; set; }
        public int SuccessfullyRemoved { get; set; }
        public int Failed { get; set; }
        public string Message { get; set; } = string.Empty;
        public DateTime ProcessedAt { get; set; }
        public List<BulkRemovalResult> Results { get; set; } = new();
    }

    public class BulkRemovalResult
    {
        public int AssignmentId { get; set; }
        public Guid? UserId { get; set; }
        public string? EmployeeName { get; set; }
        public string? DesignationName { get; set; }
        public string? DepartmentName { get; set; }
        public bool IsSuccessful { get; set; }
        public string Status { get; set; } = string.Empty; // "Removed", "Failed", "NotFound"
        public string? ErrorMessage { get; set; }
    }
}
