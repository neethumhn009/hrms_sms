using System;

namespace HRMS.Entity.DTO
{
    public class WorkDetailVerifyDTO
    {
        public Guid UserId { get; set; }
        public Guid AdminId { get; set; }
        public string? VerifierName { get; set; }
    }
}