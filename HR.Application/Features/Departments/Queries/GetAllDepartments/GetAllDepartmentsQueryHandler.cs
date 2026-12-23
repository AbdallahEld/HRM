using HR.Application.Features.Departments.DTOs;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.Departments.Queries.GetAllDepartments
{
    public class GetAllDepartmentsQueryHandler(
        IUnitOfWork unitOfWork) : IRequestHandler<GetAllDepartmentsQuery, ApiResponse<IReadOnlyList<DepartmentReadDTO>>>
    {
        public async Task<ApiResponse<IReadOnlyList<DepartmentReadDTO>>> Handle(GetAllDepartmentsQuery request, CancellationToken cancellationToken)
        {
            var departments = await unitOfWork._DepartmentRepository.GetAllAsync(cancellationToken: cancellationToken);

            var departmentReadDTOs = departments.Select(d => new DepartmentReadDTO
            {
                Id = d.Id,
                Name = d.Name,
                HeadCount = d.HeadCount,
                CostCenter = d.CostCenter,
                ParentDepartmentId = d.ParentDepartmentId,
                ManagerId = d.ManagerId
            }).ToList();

            return ApiResponse<IReadOnlyList<DepartmentReadDTO>>.SuccessResponse(departmentReadDTOs, "Departments retrieved successfully");
        }
    }
}
