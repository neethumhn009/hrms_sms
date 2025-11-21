namespace HRMS.Entity.DTO.UserVerifyDTO
{
    /// <summary>
    /// DTO for user verification details containing all verifiable user fields.
    /// Used to display user information with verification status for administrative review.
    /// </summary>
    public class UserVerificationDetailsDto
    {
        /// <summary>
        /// Unique identifier for the user
        /// </summary>
        public required string UserId { get; set; }

        /// <summary>
        /// Full name of the employee (First + Middle + Last)
        /// </summary>
        public string? EmployeeName { get; set; }

        public string? Email { get; set; }

        /// <summary>
        /// Primary phone number of the user
        /// </summary>
        public string? PhoneNumber { get; set; }

        /// <summary>
        /// Date of birth of the user
        /// </summary>
        public DateOfBirthWithIdProofs? DateOfBirth { get; set; }

        /// <summary>
        /// PAN (Permanent Account Number) for tax identification
        /// </summary>
        public PanCardWithIdProofs? PanNumber { get; set; }

        /// <summary>
        /// Employee ID for the user
        /// </summary>
        public string? EmployeeId { get; set; }
        /// <summary>
        /// Permanent address of the user
        /// </summary>
        public PermanentAddressWithIdProofs? PermanentAddress { get; set; }

        /// <summary>
        /// Current residential address of the user
        /// </summary>
        public CurrentAddressWithIdProofs? CurrentAddress { get; set; }

        /// <summary>
        /// Alternate/secondary phone number
        /// </summary>
        public string? AlternatePhoneNumber { get; set; }

        /// <summary>
        /// Blood group of the user (A+, B+, O+, AB+, A-, B-, O-, AB-)
        /// </summary>
        public string? BloodGroup { get; set; }

        /// <summary>
        /// Marital status of the user (Single, Married, Divorced, Widowed)
        /// </summary>
        public string? MaritalStatus { get; set; }

        /// <summary>
        /// Educational qualifications and background
        /// </summary>
        public List<EducationDto>? Education { get; set; }

        /// <summary>
        /// Emergency contact details (name, relationship, phone)
        /// </summary>
        public List<EmergencyContactDto>? EmergencyContacts { get; set; }

        /// <summary>
        /// Dictionary containing verification status for each field
        /// Key: Field name (e.g., "Email", "PhoneNumber")
        /// Value: Verification details including status, verified date, and admin who verified
        /// </summary>
        public Dictionary<string, FieldVerificationStatus> VerificationStatuses { get; set; } = new();

        /// <summary>
        /// Overall verification completion percentage (0-100)
        /// </summary>
        public decimal VerificationCompletionPercentage { get; set; }

        /// <summary>
        /// Date when the user profile was created
        /// </summary>
        public DateTime CreatedDate { get; set; }

        /// <summary>
        /// Date when the user profile was last updated
        /// </summary>
        public DateTime LastUpdatedDate { get; set; }

        /// <summary>
        /// User's profile image name/path
        /// </summary>
        public string? ProfileImageName { get; set; }

        /// <summary>
        /// School ID the user belongs to
        /// </summary>
        public int SchoolId { get; set; }

        /// <summary>
        /// User status (Active, Inactive, etc.)
        /// </summary>
        public string? Status { get; set; }

    }


    // Get Dto type class 
    public class DateOfBirthWithIdProofs
    {
        public DateTime? DOB { get; set; }
        public List<string>? IdProofs { get; set; }

    }

    public class PanCardWithIdProofs
    {
        public string? PanNumber { get; set; }
        public List<string>? IdProofs { get; set; }

    }

    public class PermanentAddressWithIdProofs
    {
        public string? PermanentAddress { get; set; }
        public List<string>? IdProofs { get; set; }

    }

    public class CurrentAddressWithIdProofs
    {
        public string? CurrentAddress { get; set; }
        public List<string>? IdProofs { get; set; }

    }

    public record AnonIdProof(
        Guid UserId,
        string DocumentType,
        string DocumentNumber,
        string FilePath,
        bool IsVerified,
        bool UseAsCurrentAddressProof,
        bool UseAsPermanentAddressProof,
        bool UseAsDateOfBirthProof
    );


    /// <summary>
    /// Represents the verification status of a specific field
    /// </summary>
    public class FieldVerificationStatus
    {
        /// <summary>
        /// Whether the field is verified or not
        /// </summary>
        public bool IsVerified { get; set; }

        /// <summary>
        /// Date and time when the field was verified
        /// </summary>
        public DateTime? VerifiedDate { get; set; }

        /// <summary>
        /// ID of the admin who verified this field
        /// </summary>
        public string? VerifiedByAdminId { get; set; }

        /// <summary>
        /// Name of the admin who verified this field
        /// </summary>
        public string? VerifiedByAdminName { get; set; }

        /// <summary>
        /// Any additional notes or comments about the verification
        /// </summary>
        public string? VerificationNotes { get; set; }
    }
}