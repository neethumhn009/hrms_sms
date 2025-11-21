using HRMS.Entity.Common.Enum;

namespace HRMS.Entity.DTO.CompOffDTO
{
    public class CompOffDto
    {
        public int Id { get; set; }
        public Guid? UserId { get; set; }
        public string? EmployeeId { get; set; }

        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public CompOffStatus Status { get; set; }
        public int? PunchId { get; set; }
        public DateTime? PunchDate { get; set; }
        public string? PunchStatus { get; set; }
        // public decimal? CreditedLeaves { get; set; }
        // public DateTime CreatedAt { get; set; }
    }
}
