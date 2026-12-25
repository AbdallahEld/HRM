using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Employee.DTOs;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;
using EmployeeEntity = HR.Domain.Data.Entities.Employee;

namespace HR.Application.Features.Employee.Queries.GetEmployeeById
{
    public class GetEmployeeByIdQueryHandler (
        IUnitOfWork unitOfWork) : IRequestHandler<GetEmployeeByIdQuery, ApiResponse<EmployeeReadDTO>>
    {
        public async Task<ApiResponse<EmployeeReadDTO>> Handle(GetEmployeeByIdQuery request, CancellationToken cancellationToken)
        {
            var employee = await unitOfWork._EmployeeRepository.GetAsync(e => e.Id == request.Id, trackChanges: false, cancellationToken);
            if (employee == null)
            {
                throw new NotFoundException(nameof(HR.Domain.Data.Entities.Employee), request.Id);
            }

            var employeeReadDTO = new EmployeeReadDTO()
            {
                Id = employee.Id,
                FirstName = employee.FirstName,
                LastName = employee.LastName,
                DateOfBirth = employee.DateOfBirth,
                Gender = employee.Gender,
                PhoneNumber = employee.PhoneNumber,
                NationalId = employee.NationalId,
                EmploymentType = employee.EmploymentType,
                EmploymentStatus = employee.EmploymentStatus,
                ProbationEndDate = employee.ProbationEndDate,
                BaseSalary = employee.BaseSalary,
                HourlyRate = employee.HourlyRate,
                Position = employee.Position,
                HireDate = employee.HireDate,
                Nationality = employee.Nationality,
                ManagerId = employee.ManagerId,
                DepartmentId = employee.DepartmentId,
                DefaultShiftId = employee.DefaultShiftId
            };

            return ApiResponse<EmployeeReadDTO>.SuccessResponse(employeeReadDTO, "Employee retrieved successfully");
        }
    }
}
