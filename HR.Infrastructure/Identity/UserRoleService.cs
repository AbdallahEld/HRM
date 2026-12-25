using HR.Application.Common.Interfaces;
using HR.Application.Shared;
using HR.Domain.Data.Entities.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HR.Infrastructure.Identity
{
    public class UserRoleService (UserManager<User> userManager) : IUserRoleService
    {
        public async Task<ApiResponse<bool>> AddRoleByEmployeeIdAsync(
            int employeeId,
            string roleName,
            CancellationToken cancellationToken = default)
        {
            var user = await userManager.Users
                .FirstOrDefaultAsync(u => u.EmployeeId == employeeId, cancellationToken);

            if (user == null)
                return ApiResponse<bool>.SuccessResponse(false, "No user account linked to employee.");

            if (await userManager.IsInRoleAsync(user, roleName))
                return ApiResponse<bool>.SuccessResponse(true, "User already has the role.");

            var identityResult = await userManager.AddToRoleAsync(user, roleName);
            if (!identityResult.Succeeded)
            {
                var errors = identityResult.Errors.Select(e => e.Description).ToList();
                return ApiResponse<bool>.FailureResponse(errors, $"Failed to assign '{roleName}' role.");
            }

            return ApiResponse<bool>.SuccessResponse(true, $"Role '{roleName}' assigned successfully.");
        }

        public async Task<ApiResponse<bool>> RemoveRoleByEmployeeIdAsync(int employeeId, string roleName, CancellationToken cancellationToken = default)
        {
            var user = await userManager.Users
                .FirstOrDefaultAsync(u => u.EmployeeId == employeeId, cancellationToken);

            if (user == null)
                return ApiResponse<bool>.SuccessResponse(false, "No user account linked to employee.");

            if (!await userManager.IsInRoleAsync(user, roleName))
                return ApiResponse<bool>.SuccessResponse(true, "User is not in the role.");

            var identityResult = await userManager.RemoveFromRoleAsync(user, roleName);
            if (!identityResult.Succeeded)
            {
                var errors = identityResult.Errors.Select(e => e.Description).ToList();
                return ApiResponse<bool>.FailureResponse(errors, $"Failed to remove '{roleName}' role.");
            }

            return ApiResponse<bool>.SuccessResponse(true, $"Role '{roleName}' removed successfully.");
        }
    }
}
