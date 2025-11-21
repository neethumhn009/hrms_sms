using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO.ReimbursementDTO
{
    public enum ReimbursementStatus
    {
        Pending = 0,
        Approved = 1,
        Rejected = 2
    }

    public class ReimbursementCreateDto
    {
        [Required]
        public Guid UserId { get; set; }

        [Required]
        public string Component { get; set; } = default!;

        [Required, Range(typeof(decimal), "10", "9999999999")]
        public decimal DeclaredAmount { get; set; }

        [Required]
        public string Comment { get; set; } = default!;

        [Required, MinLength(1), MaxLength(1)]
        public List<IFormFile> Files { get; set; } = new();
    }

    public class ReimbursementDto
    {
        public int Id { get; set; }
        public int SchoolId { get; set; }
        public Guid UserId { get; set; }
        public string? EmployeeId { get; set; }
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public int? WorkLocationId { get; set; }
        public string? Component { get; set; }
        public decimal DeclaredAmount { get; set; }
        public string? DocumentPath { get; set; }
        public string? Comment { get; set; }
        public ReimbursementStatus Status { get; set; }
        public DateTime CreatedDate { get; set; }
        public Guid? ApprovedBy { get; set; }
        public Guid? RejectedBy { get; set; }
    }
    public class ReimbursementPendingRequest
    {
        [Required] public Guid AdminId { get; set; }
        [Required, Range(1, int.MaxValue)] public int SchoolId { get; set; }
    }
    public class ReimbursementApproveRequest
    {
        [Required] public Guid AdminId { get; set; }
        [Required, Range(1, int.MaxValue)] public int SchoolId { get; set; }
    }
    public class ReimbursementRejectRequest
    {
        [Required] public Guid AdminId { get; set; }
        [Required, Range(1, int.MaxValue)] public int SchoolId { get; set; }
    }
}
