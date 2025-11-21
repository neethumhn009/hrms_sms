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
    public class PunchRequestDto
    {
        [Required(ErrorMessage = "UserId is mandatory")]
        public Guid UserId { get; set; }
        public int? SchoolId { get; set; }   // NEW
        public DateTime? FirstClockInTime { get; set; }   
        public DateTime? FirstClockOutTime { get; set; }
        public DateTime? SecondClockInTime { get; set; }
        public DateTime? SecondClockOutTime { get; set; }
        public WfhOrWfo? WfhOrWfo { get; set; }
        public int? Outstanding { get; set; }
    }

    // Custom validation attribute for IP address
    public class ValidIpAddressAttribute : ValidationAttribute
    {
        public override bool IsValid(object value)
        {
            if (value == null) return false; // IP address is required
            
            if (value is string ipAddress)
            {
                // Remove whitespace
                ipAddress = ipAddress.Trim();
                
                // Check for empty or whitespace-only strings
                if (string.IsNullOrWhiteSpace(ipAddress))
                {
                    ErrorMessage = "IP Address cannot be empty or contain only whitespace";
                    return false;
                }
                
                // Check for special characters that are clearly not valid in IP addresses
                var invalidChars = new char[] { '@', '$', '#', '%', '&', '*', '!', '?', '<', '>', '|', '\\', '/', '+', '=', '~', '`' };
                if (ipAddress.Any(c => invalidChars.Contains(c)))
                {
                    ErrorMessage = "IP Address contains invalid characters. Only numbers, dots (IPv4), colons (IPv6), and square brackets are allowed";
                    return false;
                }
                
                // Try to parse as IPAddress (supports both IPv4 and IPv6)
                if (IPAddress.TryParse(ipAddress, out IPAddress parsedIp))
                {
                    // Additional validation for private/public IP ranges if needed
                    // For now, we'll accept any valid IP format
                    return true;
                }
                
                ErrorMessage = "Please provide a valid IP address in IPv4 (e.g., 192.168.1.1) or IPv6 (e.g., 2001:db8::1) format";
                return false;
            }
            
            ErrorMessage = "IP Address must be a string";
            return false;
        }
    }

    // You'll need to define these other validation attributes or import them from another file
    //public class ValidClockInTimeAttribute : ValidationAttribute
    //{
    //    public override bool IsValid(object value)
    //    {
    //        if (value == null) return true;
            
    //        if (value is DateTime clockInTime)
    //        {
    //            var now = DateTime.UtcNow;
    //            var minAllowedTime = now.AddDays(0);
    //            var maxAllowedTime = now.AddDays(0);
                
    //            if (clockInTime < minAllowedTime || clockInTime > maxAllowedTime)
    //            {
    //                ErrorMessage = $"Clock-in time must be between {minAllowedTime:yyyy-MM-dd HH:mm} and {maxAllowedTime:yyyy-MM-dd HH:mm}";
    //                return false;
    //            }
                
    //            return true;
    //        }
            
    //        return false;
    //    }
    //}

    //public class ValidClockOutTimeAttribute : ValidationAttribute
    //{
    //    public override bool IsValid(object value)
    //    {
    //        if (value == null) return true; // Clock-out time is optional
            
    //        if (value is DateTime clockOutTime)
    //        {
    //            var now = DateTime.UtcNow;
    //            var minAllowedTime = now.AddDays(0);
    //            var maxAllowedTime = now.AddDays(0);
                
    //            if (clockOutTime < minAllowedTime || clockOutTime > maxAllowedTime)
    //            {
    //                ErrorMessage = $"Clock-out time must be between {minAllowedTime:yyyy-MM-dd HH:mm} and {maxAllowedTime:yyyy-MM-dd HH:mm}";
    //                return false;
    //            }
                
    //            return true;
    //        }
            
    //        return false;
    //    }
    //}

    //public class ValidClockTimeAttribute : ValidationAttribute
    //{
    //    public override bool IsValid(object value)
    //    {
    //        if (value == null) return true; // Optional time fields
            
    //        if (value is DateTime clockTime)
    //        {
    //            var now = DateTime.UtcNow;
    //            var minAllowedTime = now.AddDays(0);
    //            var maxAllowedTime = now.AddDays(0);
                
    //            if (clockTime < minAllowedTime || clockTime > maxAllowedTime)
    //            {
    //                ErrorMessage = $"Clock time must be between {minAllowedTime:yyyy-MM-dd HH:mm} and {maxAllowedTime:yyyy-MM-dd HH:mm}";
    //                return false;
    //            }
                
    //            return true;
    //        }
            
    //        return false;
    //    }
    //}
}
