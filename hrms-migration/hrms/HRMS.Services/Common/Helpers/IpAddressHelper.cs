using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using System.Net;

namespace HRMS.Services.Common.Helpers
{
    public static class IpAddressHelper
    {
        /// <summary>
        /// Gets the client's IP address from the HTTP context, considering various headers and proxies
        /// </summary>
        /// <param name="httpContext">The HTTP context</param>
        /// <returns>The client's IP address as a string</returns>
        public static string GetClientIpAddress(HttpContext httpContext)
        {
            if (httpContext == null)
                return "Unknown";

            // List of headers to check for IP address (in order of preference)
            var ipHeaders = new[]
            {
                "CF-Connecting-IP",     // Cloudflare
                "True-Client-IP",       // Cloudflare Enterprise
                "X-Real-IP",           // Nginx proxy
                "X-Forwarded-For",     // Standard proxy header
                "X-Client-IP",         // Some proxies
                "X-Cluster-Client-IP", // Cluster environments
                "Forwarded-For",       // Some older proxies
                "Forwarded"            // RFC 7239
            };

            // Check each header for IP address
            foreach (var header in ipHeaders)
            {
                var headerValue = httpContext.Request.Headers[header].FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(headerValue))
                {
                    // X-Forwarded-For can contain multiple IPs separated by commas
                    // The first one is usually the original client IP
                    var ip = headerValue.Split(',')[0].Trim();
                    
                    if (IsValidIpAddress(ip))
                        return ip;
                }
            }

            // If no valid IP found in headers, use the remote IP address
            var remoteIp = httpContext.Connection.RemoteIpAddress;
            if (remoteIp != null)
            {
                // Handle IPv4 mapped to IPv6 (common in Docker/localhost scenarios)
                if (remoteIp.IsIPv4MappedToIPv6)
                    return remoteIp.MapToIPv4().ToString();
                
                // Handle localhost/loopback addresses
                if (IPAddress.IsLoopback(remoteIp))
                    return "127.0.0.1";
                
                return remoteIp.ToString();
            }

            // Fallback
            return "Unknown";
        }

        /// <summary>
        /// Validates if the given string is a valid IP address
        /// </summary>
        /// <param name="ip">IP address string to validate</param>
        /// <returns>True if valid, false otherwise</returns>
        private static bool IsValidIpAddress(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip))
                return false;

            // Remove any port numbers (e.g., "192.168.1.1:8080" -> "192.168.1.1")
            var ipOnly = ip.Split(':')[0];

            // Try to parse as IP address
            if (IPAddress.TryParse(ipOnly, out var parsedIp))
            {
                // Exclude private/internal IP ranges if needed for security
                // For now, we'll accept all valid IPs
                return true;
            }

            return false;
        }

        /// <summary>
        /// Gets detailed IP information including all headers for debugging
        /// </summary>
        /// <param name="httpContext">The HTTP context</param>
        /// <returns>Dictionary containing all IP-related information</returns>
        public static Dictionary<string, string> GetDetailedIpInfo(HttpContext httpContext)
        {
            var info = new Dictionary<string, string>();

            if (httpContext == null)
            {
                info["Error"] = "HttpContext is null";
                return info;
            }

            // Add remote IP
            info["RemoteIpAddress"] = httpContext.Connection.RemoteIpAddress?.ToString() ?? "Not available";
            info["LocalIpAddress"] = httpContext.Connection.LocalIpAddress?.ToString() ?? "Not available";

            // Add all relevant headers
            var headers = new[]
            {
                "CF-Connecting-IP", "True-Client-IP", "X-Real-IP", "X-Forwarded-For",
                "X-Client-IP", "X-Cluster-Client-IP", "Forwarded-For", "Forwarded"
            };

            foreach (var header in headers)
            {
                var value = httpContext.Request.Headers[header].FirstOrDefault();
                info[$"Header-{header}"] = value ?? "Not present";
            }

            info["DetectedClientIP"] = GetClientIpAddress(httpContext);

            return info;
        }
    }
}
