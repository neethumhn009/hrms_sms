using System;

namespace HRMS.Entity.DTO
{
    public class FamilyMemberDto
    {
        public int Id { get; set; }
        public Guid UserId { get; set; }
        public string Name { get; set; }
        public string Relationship { get; set; }
        public DateOnly? DateOfBirth { get; set; }
        public bool IsDependent { get; set; }
    }
}