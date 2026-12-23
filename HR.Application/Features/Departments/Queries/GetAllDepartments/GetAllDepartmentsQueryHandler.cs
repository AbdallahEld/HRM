using HR.Application.Features.Departments.DTOs;
using HR.Application.Shared;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using MediatR;
using System.Linq.Expressions;

namespace HR.Application.Features.Departments.Queries.GetAllDepartments
{
    public class GetAllDepartmentsQueryHandler(
        IUnitOfWork unitOfWork) : IRequestHandler<GetAllDepartmentsQuery, ApiResponse<PagedResult<DepartmentReadDTO>>>
    {

        public async Task<ApiResponse<PagedResult<DepartmentReadDTO>>> Handle(GetAllDepartmentsQuery request, CancellationToken cancellationToken)
        {
            var search = request.SearchTerm?.Trim();

            Expression<Func<Department, bool>> filter = d =>
                (string.IsNullOrEmpty(search) || d.Name.Contains(search) || d.CostCenter.Contains(search)) &&
                (!request.ParentDepartmentId.HasValue || d.ParentDepartmentId == request.ParentDepartmentId.Value);

            var (departments, totalCount) = await unitOfWork._DepartmentRepository.GetPagedAsync(
                pageNumber: request.PageNumber,
                pageSize: request.PageSize,
                filter: filter,
                sortBy: request.SortBy,
                isDescending: request.IsDescending,
                trackChanges: false,
                cancellationToken: cancellationToken);

            var items = departments.Select(d => new DepartmentReadDTO
            {
                Id = d.Id,
                Name = d.Name,
                HeadCount = d.HeadCount,
                CostCenter = d.CostCenter,
                ParentDepartmentId = d.ParentDepartmentId,
                ManagerId = d.ManagerId
            }).ToList();

            var pagedResult = new PagedResult<DepartmentReadDTO>
            {
                Items = items,
                PageNumber = request.PageNumber,
                PageSize = request.PageSize,
                TotalCount = totalCount
            };

            return ApiResponse<PagedResult<DepartmentReadDTO>>.SuccessResponse(pagedResult, "Departments retrieved successfully");
        }
    }
}
