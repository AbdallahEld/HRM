using HR.Application.Shared;
using HR.Domain.UnitOfWork;

namespace HR.Application.Features.Departments.Services.DepartmentHierarchyValidator
{
    public class DepartmentHierarchyValidator (
        IUnitOfWork unitOfWork) : IDepartmentHierarchyValidator
    {
        public async Task<ApiResponse<int>> ValidateNoCycleAsync(int departmentId, int newParentId)
        {
            if (departmentId == newParentId)
            {
                return ApiResponse<int>.FailureResponse(
                    new List<string> { "A department cannot be its own parent." },
                    "Hierarchy validation failed");
            }

            var visited = new HashSet<int> { departmentId };
            int? currentParentId = newParentId;

            while (currentParentId.HasValue)
            {
                if (!visited.Add(currentParentId.Value))
                {
                    return ApiResponse<int>.FailureResponse(
                        new List<string> { "Invalid parent department: this change would create a circular hierarchy." },
                        "Hierarchy validation failed");
                }

                var parent = await unitOfWork._DepartmentRepository.GetByIdAsync(currentParentId.Value);
                if(parent == null)
                {
                    break;
                }

                currentParentId = parent.ParentDepartmentId;
            }

            return ApiResponse<int>.SuccessResponse(newParentId, "Hierarchy validation succeeded");
        }
    }
}
