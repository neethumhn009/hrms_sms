namespace HRMS.Entity.DTO.UserVerifyDTO
{
    public class NotifyMissingInfoResult
    {
        public int Attempted { get; set; }
        public int Notified { get; set; }
        public int SkippedNoMissingData { get; set; }
        public int SkippedNoOfficialEmail { get; set; }
        public List<string> FailedUsers { get; set; } = new();
    }
}