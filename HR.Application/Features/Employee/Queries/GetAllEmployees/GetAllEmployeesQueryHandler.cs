using HR.Application.Features.Employee.DTOs;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;
using System.Linq.Expressions;
using EmployeeEntity = HR.Domain.Data.Entities.Employee;

namespace HR.Application.Features.Employee.Queries.GetAllEmployees
{
    public class GetAllEmployeesQueryHandler (
        IUnitOfWork unitOfWork) : IRequestHandler<GetAllEmployeesQuery, ApiResponse<PagedResult<EmployeeReadDTO>>>
    {
        public async Task<ApiResponse<PagedResult<EmployeeReadDTO>>> Handle(GetAllEmployeesQuery request, CancellationToken cancellationToken)
        {
            var search = request.SearchTerm?.Trim();

            Expression<Func<EmployeeEntity, bool>> filter = e =>
                (string.IsNullOrEmpty(search) ||
                    e.FirstName.Contains(search) ||
                    e.LastName.Contains(search) ||
                    e.Position.Contains(search)) &&
                (!request.DepartmentId.HasValue || e.DepartmentId == request.DepartmentId.Value) &&
                (!request.EmploymentStatus.HasValue || e.EmploymentStatus == request.EmploymentStatus.Value) &&
                (!request.EmploymentType.HasValue || e.EmploymentType == request.EmploymentType.Value);

            var (employees, totalCount) = await unitOfWork._EmployeeRepository.GetPagedAsync(
                pageNumber: request.PageNumber,
                pageSize: request.PageSize,
                filter: filter,
                sortBy: request.SortBy,
                isDescending: request.IsDescending,
                trackChanges: false,
                cancellationToken: cancellationToken);

            var items = employees.Select(e => new EmployeeReadDTO
            {
                Id = e.Id,
                FirstName = e.FirstName,
                LastName = e.LastName,
                DateOfBirth = e.DateOfBirth,
                Gender = e.Gender,
                PhoneNumber = e.PhoneNumber,
                NationalId = e.NationalId,
                EmploymentType = e.EmploymentType,
                EmploymentStatus = e.EmploymentStatus,
                ProbationEndDate = e.ProbationEndDate,
                BaseSalary = e.BaseSalary,
                HourlyRate = e.HourlyRate,
                Position = e.Position,
                HireDate = e.HireDate,
                Nationality = e.Nationality,
                ManagerId = e.ManagerId,
                DepartmentId = e.DepartmentId,
                DefaultShiftId = e.DefaultShiftId
            }).ToList();

            var pagedResult = new PagedResult<EmployeeReadDTO>
            {
                Items = items,
                PageNumber = request.PageNumber,
                PageSize = request.PageSize,
                TotalCount = totalCount
            };

            return ApiResponse<PagedResult<EmployeeReadDTO>>.SuccessResponse(pagedResult, "Employees retrieved successfully");
        }
    }
}
