using System;
using HRMS.Entity.Models;

namespace HRMS.Entity.DTO
{
    public class CertificationDto
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public CourseType CourseType { get; set; }
        public string CertificationTitle { get; set; }
        public DateTime UploadedAtUtc { get; set; }
        public bool IsVerified { get; set; }
        public Guid? VerifiedByAdminId { get; set; }
        public string? VerifiedBy { get; set; }
        public string FilePath { get; set; }
    }
}