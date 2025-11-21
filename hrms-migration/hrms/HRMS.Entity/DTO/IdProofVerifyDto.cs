using System;

namespace HRMS.Entity.DTO
{
    public class IdProofVerifyDto
    {
        public Guid UserId { get; set; }          // Must match the record's UserId
        public Guid AdminId { get; set; }         // Verifier (admin)
        public string? VerifierName { get; set; } // Optional friendly name to store in VerifiedBy
    }
}