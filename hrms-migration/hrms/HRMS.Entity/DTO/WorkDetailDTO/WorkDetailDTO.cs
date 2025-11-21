using System;
using HRMS.Entity.Models;

namespace HRMS.Entity.DTO
{
    public class WorkDetailDTO
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public string CompanyName { get; set; }
        public string? Description { get; set; }
        public WorkDocumentType DocumentType { get; set; }
        public DateTime UploadedAtUtc { get; set; }
        public bool IsVerified { get; set; }
        public Guid? VerifiedByAdminId { get; set; }
        public string? VerifiedBy { get; set; }
        public string FilePath { get; set; }
    }
}