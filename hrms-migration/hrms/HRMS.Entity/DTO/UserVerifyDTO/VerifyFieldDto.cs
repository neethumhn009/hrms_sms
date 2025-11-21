namespace HRMS.Entity.DTO.UserVerifyDTO
{
    public class VerifyFieldDto
    {
        public required Guid UserId { get; set; }
        public required List<string> FieldName { get; set; }
        public bool IsVerified { get; set; }
    }
}