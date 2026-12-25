using HR.Application.Features.Employee.DTOs;
using HR.Application.Shared;
using HR.Domain.Data.Entities.Enums;
using MediatR;

namespace HR.Application.Features.Employee.Queries.GetAllEmployees
{
    public class GetAllEmployeesQuery : IRequest<ApiResponse<PagedResult<EmployeeReadDTO>>>
    {
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public string? SearchTerm { get; set; }
        public int? DepartmentId { get; set; }
        public EmploymentStatus? EmploymentStatus { get; set; }
        public EmploymentType? EmploymentType { get; set; }
        public string? SortBy { get; set; } = "Id";
        public bool IsDescending { get; set; } = false;
    }
}
