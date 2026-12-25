using HR.Application.Common.Constants;
using HR.Application.Common.Interfaces;
using HR.Application.Shared;
using HR.Domain.Data.Entities.Identity;
using HR.Domain.UnitOfWork;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HR.Application.Features.Employee.Commands.PromoteToDepartmentManager
{
    public class PromoteToDepartmentManagerCommandHandler(
        IUnitOfWork unitOfWork,
        IUserRoleService userRoleService) : IRequestHandler<PromoteToDepartmentManagerCommand, ApiResponse<int>>
    {
        public async Task<ApiResponse<int>> Handle(PromoteToDepartmentManagerCommand request, CancellationToken cancellationToken)
        {
            var employee = await unitOfWork._EmployeeRepository
                 .GetAsync(e => e.Id == request.EmployeeId, trackChanges: false, cancellationToken: cancellationToken);

            if (employee == null)
            {
                return ApiResponse<int>.FailureResponse(new List<string> { "Employee not found." });
            }

            if (employee.EmploymentStatus == Domain.Data.Entities.Enums.EmploymentStatus.Terminated)
                return ApiResponse<int>.FailureResponse(new List<string> { "Terminated employees cannot be promoted to department manager." });

            var department = await unitOfWork._DepartmentRepository.GetAsync(d => d.Id == employee.DepartmentId, trackChanges: false, cancellationToken: cancellationToken);

            if (department == null)
                return ApiResponse<int>.FailureResponse(new List<string> { "Employee is not assigned to a valid department." });

            if (department.ManagerId == employee.Id)
                return ApiResponse<int>.FailureResponse(new List<string> { "This employee is already the manager of their department." });

            var alreadyManagedDept = await unitOfWork._DepartmentRepository.GetAsync(d => d.ManagerId == employee.Id && d.Id == department.Id, trackChanges: false, cancellationToken: cancellationToken);

            if (alreadyManagedDept != null)
                return ApiResponse<int>.FailureResponse(new List<string> { "This employee already manages another department." });

            int? oldManagerId = department.ManagerId;

            int? upperManagerId = null;
            if (department.ParentDepartmentId.HasValue)
            {
                var parentDept = await unitOfWork._DepartmentRepository.GetAsync(d => d.Id == department.ParentDepartmentId.Value, trackChanges: false, cancellationToken: cancellationToken);
                upperManagerId = parentDept?.ManagerId;
            }

            await unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                employee.ManagerId = upperManagerId;
                department.ManagerId = employee.Id;

                unitOfWork._DepartmentRepository.UpdateAsync(department);
                unitOfWork._EmployeeRepository.UpdateAsync(employee);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork._EmployeeRepository.AssignManagerToDepartmentEmployeesAsync(employee.DepartmentId, employee.Id, cancellationToken);

                if (oldManagerId.HasValue)
                {
                    var removeRoleResult = await userRoleService.RemoveRoleByEmployeeIdAsync(oldManagerId.Value, SystemRoles.DepartmentHead, cancellationToken);

                    if (!removeRoleResult.Success)
                    {
                        await unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return ApiResponse<int>.FailureResponse(removeRoleResult.Errors, removeRoleResult.Message);
                    }

                    var addRoleResult = await userRoleService.AddRoleByEmployeeIdAsync(employee.Id, SystemRoles.DepartmentHead, cancellationToken);
                    if (!addRoleResult.Success)
                    {
                        await unitOfWork.RollbackTransactionAsync(cancellationToken);
                        return ApiResponse<int>.FailureResponse(addRoleResult.Errors, removeRoleResult.Message);
                    }


                }
                await unitOfWork.CommitTransactionAsync(cancellationToken);

                return ApiResponse<int>.SuccessResponse(employee.Id, $"Employee promoted to Manager of '{department.Name}' department successfully");
            }
            catch
            {
                await unitOfWork.RollbackTransactionAsync(cancellationToken);
                throw;
            }
        }
    }
}