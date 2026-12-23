using HR.Application.Features.Departments.DTOs;
using HR.Application.Shared;
using MediatR;

namespace HR.Application.Features.Departments.Queries.GetAllDepartments
{
    public class GetAllDepartmentsQuery : IRequest<ApiResponse<PagedResult<DepartmentReadDTO>>>
    {
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public string? SearchTerm { get; set; }
        public int? ParentDepartmentId { get; set; }
        public string? SortBy { get; set; } = "Id";
        public bool IsDescending { get; set; } = false;
    }
}
