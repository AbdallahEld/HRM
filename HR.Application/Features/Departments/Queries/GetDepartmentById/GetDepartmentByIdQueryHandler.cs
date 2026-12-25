using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Departments.DTOs;
using HR.Application.Shared;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.Departments.Queries.GetDepartmentById
{
    public class GetDepartmentByIdQueryHandler(
        IUnitOfWork unitOfWork) : IRequestHandler<GetDepartmentByIdQuery, ApiResponse<DepartmentReadDTO>>
    {
        public async Task<ApiResponse<DepartmentReadDTO>> Handle(GetDepartmentByIdQuery request, CancellationToken cancellationToken)
        {
            var department = await unitOfWork._DepartmentRepository.GetAsync(
                filter: d => d.Id == request.Id,
                trackChanges: false,
                cancellationToken: cancellationToken);


            if (department == null)
            {
                throw new NotFoundException(nameof(Department), request.Id);
            }

            var departmentReadDTO = new DepartmentReadDTO
            {
                Id = department.Id,
                Name = department.Name,
                CostCenter = department.CostCenter,
                HeadCount = department.HeadCount,
                ParentDepartmentId = department.ParentDepartmentId,
                ManagerId = department.ManagerId
            };

            return ApiResponse<DepartmentReadDTO>.SuccessResponse(departmentReadDTO, "Department retrieved successfully");
        }
    }
}
