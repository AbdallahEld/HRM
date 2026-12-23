using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Departments.Services.DepartmentCapacityValidator;
using HR.Application.Features.Departments.Services.DepartmentHierarchyValidator;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.Departments.Commands.UpdateDepartment
{
    public class UpdateDepartmentCommandHandler (
        IUnitOfWork unitOfWork,
        IDepartmentCapacityValidator capacityValidator,
        IDepartmentHierarchyValidator hierarchyValidator) : IRequestHandler<UpdateDepartmentCommand, ApiResponse<int>>
    {
        public async Task<ApiResponse<int>> Handle(UpdateDepartmentCommand request, CancellationToken cancellationToken)
        {
            var department = await unitOfWork._DepartmentRepository.GetByIdAsync(request.Id);
            
            if (department == null)
            {
                throw new NotFoundException($"Department With Id = {request.Id} is not Found");
            }

            if (request.ParentDepartmentId.HasValue)
            {
                var cycleResult = await hierarchyValidator.ValidateNoCycleAsync(request.Id, request.ParentDepartmentId.Value);
                if (!cycleResult.Success)
                    return cycleResult;

                var childResult = await capacityValidator.ValidateChildCapacityAsync(request.ParentDepartmentId.Value, request.HeadCount, request.Id);
                if (!childResult.Success)
                    return childResult;
            }

            var parentResult = await capacityValidator.ValidateParentCapacityAsync(request.Id, request.HeadCount);
            if(!parentResult.Success)
                return parentResult;

            department.Name = request.Name;
            department.CostCenter = request.CostCenter;
            department.HeadCount = request.HeadCount;
            department.ParentDepartmentId = request.ParentDepartmentId;
            department.ManagerId = request.ManagerId;

            unitOfWork._DepartmentRepository.UpdateAsync(department);
            await unitOfWork.SaveChangesAsync();

            return ApiResponse<int>.SuccessResponse(department.Id, $"Department with Id: {department.Id} successfully updated");
        }
    }
}
