using HRMS.Entity.DTO.UserDTO;
using HRMS.Services.Common.Behaviors;
using HRMS.Services.Common.Constant;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HRMS.Services.Common
{
    public static class AdminValidation
    {
        private static readonly HashSet<string> AllowedRoles =
            new(new[] { "it_head", "hrms_admin", "super_admin" }, StringComparer.OrdinalIgnoreCase);

        public static async Task<ActionResult?> ValidateAdminAsync(
            IGenericUserClientRepository userClient,
            Guid adminId)
        {
            if (adminId == Guid.Empty)
                return new BadRequestObjectResult(new { Message = "Invalid adminId format.", ErrorCode = "ADMIN_ID_MALFORMED" });

            var result = await userClient.GetAsync<Result<UserResponse>>($"{ApiConstants.GetUserDetails}/{adminId}");
            if (!result.Success || result.Data == null)
            {
                return new BadRequestObjectResult(new
                {
                    Message = "Invalid adminId. The specified admin does not exist.",
                    AdminId = adminId,
                    ErrorCode = "ADMIN_NOT_FOUND"
                });
            }

            var roles = result.Data.Roles ?? new List<string>();

            // ? Authorize if the user has ANY of the allowed roles
            var isAuthorized = roles.Any(r => AllowedRoles.Contains(r));

            if (!isAuthorized)
            {
                return new BadRequestObjectResult(new
                {
                    Message = "The specified adminId does not have a required role. One of: IT_HEAD, HRMS_ADMIN, SUPER_ADMIN.",
                    AdminId = adminId,
                    ErrorCode = "ADMIN_ROLE_UNAUTHORIZED"
                });
            }

            return null; // OK
        }
    }
}
