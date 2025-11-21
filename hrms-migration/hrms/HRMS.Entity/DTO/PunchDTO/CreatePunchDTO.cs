using HRMS.Entity.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.PunchDTO
{
    public class CreatePunchDTO
    {
        [Required(ErrorMessage = "User ID is required")]
        public Guid UserId { get; set; }
        
        //[ValidClockInTime(ErrorMessage = "Clock-in time must be within the last 7 days and not more than 5 minutes in the future")]
        public DateTime? FirstClockInTime { get; set; } = DateTime.UtcNow;
        
        //[Required(ErrorMessage = "IP Address is required")]
        //[StringLength(45, ErrorMessage = "IP Address cannot exceed 45 characters")]
        //[ValidIpAddress(ErrorMessage = "Please provide a valid IP address (IPv4 or IPv6 format)")]
        //public string IpAddress { get; set; }
        
        public WfhOrWfo? WfhOrWfo { get; set; }
    }

    // Custom validation attribute for IP address
    
}
