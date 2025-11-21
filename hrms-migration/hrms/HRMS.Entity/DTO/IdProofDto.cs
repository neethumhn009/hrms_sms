using System;

namespace HRMS.Entity.DTO
{
    // Detail / list response
    public class IdProofDto
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public string DocumentType { get; set; }
        public string DocumentNumber { get; set; }
        public bool UseAsPhotoId { get; set; }
        public bool UseAsDateOfBirthProof { get; set; }
        public bool UseAsCurrentAddressProof { get; set; }
        public bool UseAsPermanentAddressProof { get; set; }
        public DateTime UploadedAtUtc { get; set; }
        public bool IsVerified { get; set; }
        public Guid? VerifiedByAdminId { get; set; }
        public string? VerifiedBy { get; set; }
        public string FilePath { get; set; }              // relative path for front-end
    }
}