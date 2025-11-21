using System;

namespace HRMS.Entity.DTO
{
    public class CertificationVerifyDto
    {
        public Guid UserId { get; set; }
        public Guid AdminId { get; set; }        // Verifier
        public string? VerifierName { get; set; }
    }
}