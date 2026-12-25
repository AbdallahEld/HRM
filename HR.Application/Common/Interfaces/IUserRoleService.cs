using HR.Application.Shared;

namespace HR.Application.Common.Interfaces
{
    public interface IUserRoleService
    {
        Task<ApiResponse<bool>> AddRoleByEmployeeIdAsync(
            int employeeId,
            string roleName,
            CancellationToken cancellationToken = default);

        Task<ApiResponse<bool>> RemoveRoleByEmployeeIdAsync(
            int employeeId,
            string roleName,
            CancellationToken cancellationToken = default);
    }
}
