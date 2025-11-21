using System;

namespace HRMS.Entity.DTO.UserVerifyDTO
{
    public class NotifyMissingInfoRequest
    {
        public int SchoolId { get; set; }

        /// <summary>One or more user IDs to notify</summary>
        public List<string> UserIds { get; set; } = new();

        /// <summary>
        /// If true, only send an email when the user actually has missing profile data.
        /// If false, always send (useful for nudges).
        /// </summary>
        public bool OnlyIfMissingData { get; set; } = true;
    }
}