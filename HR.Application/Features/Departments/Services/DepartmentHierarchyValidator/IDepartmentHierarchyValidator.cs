using HR.Application.Shared;

namespace HR.Application.Features.Departments.Services.DepartmentHierarchyValidator
{
    public interface IDepartmentHierarchyValidator
    {
        Task<ApiResponse<int>> ValidateNoCycleAsync(int departmentId, int newParentId);
    }
}
