using HRMS.Entity.Common.Enum;

namespace HRMS.Entity.DTO.UserVerifyDTO
{
    /// <summary>
    /// Projection class for efficient data retrieval in user verification queries.
    /// Contains only the essential fields needed for verification details to minimize data transfer.
    /// </summary>
    public sealed class UserVerificationDataProjection
    {
        public string UserId { get; set; } = string.Empty;
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
        public string? BloodGroup { get; set; }
        public string? MaritalStatus { get; set; }
        public int? EmployeeId { get; set; }
        public string? PanNumber { get; set; }
        public string? AlternatePhoneNumber { get; set; }
        public DateOnly? DOB { get; set; }
        public string? Address { get; set; }
        public string? ProfileImageName { get; set; }
        public int SchoolId { get; set; }
        public UserStatus Status { get; set; }
        public List<VerificationStatusProjection> VerificationStatuses { get; set; } = new();
    }

    /// <summary>
    /// Projection class for verification status data to optimize database queries.
    /// Contains only the essential verification fields to reduce query complexity and data transfer.
    /// </summary>
    public sealed class VerificationStatusProjection
    {
        public string FieldName { get; set; } = string.Empty;
        public bool IsVerified { get; set; }
        public DateTime? VerifiedDate { get; set; }
        public string? VerifiedByAdminId { get; set; }
    }
}