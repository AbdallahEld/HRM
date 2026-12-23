using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.Departments.Commands.DeleteDepartment
{
    public class DeleteDepartmentCommandHandler(
        IUnitOfWork unitOfWork) : IRequestHandler<DeleteDepartmentCommand, ApiResponse<int>>
    {
        public async Task<ApiResponse<int>> Handle(DeleteDepartmentCommand request, CancellationToken cancellationToken)
        {
            var department = await unitOfWork._DepartmentRepository.GetByIdAsync(request.Id, cancellationToken);

            if (department == null)
            {
                throw new NotFoundException($"Department with Id = {request.Id} not Found");
            }

            var subDepartments = await unitOfWork._DepartmentRepository.FindAsync(d => d.ParentDepartmentId == request.Id, cancellationToken);

            if (subDepartments.Any())
            {
                return ApiResponse<int>.FailureResponse(
                    new List<string> { "Cannot delete department because it has sub-departments." },
                    "Delete department failed");
            }

            var employees = await unitOfWork._EmployeeRepository
                .FindAsync(e => e.DepartmentId == request.Id, cancellationToken);

            if (employees.Any())
            {
                return ApiResponse<int>.FailureResponse(
                    new List<string> { "Cannot delete department because it has assigned employees." },
                    "Delete department failed");
            }

            var deletedDepartmentId = department.Id;

            unitOfWork._DepartmentRepository.DeleteAsync(department);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return ApiResponse<int>.SuccessResponse(deletedDepartmentId, $"department with Id: {deletedDepartmentId} deleted successfully");
        }
    }
}
