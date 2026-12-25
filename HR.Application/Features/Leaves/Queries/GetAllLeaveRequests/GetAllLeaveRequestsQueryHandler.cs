using HR.Application.Features.Leave.DTOs;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;
using System.Linq.Expressions;
using LeaveEntity = HR.Domain.Data.Entities.Leave;

namespace HR.Application.Features.Leaves.Queries.GetAllLeaveRequests
{
    public class GetAllLeaveRequestsQueryHandler (
        IUnitOfWork unitOfWork ) : IRequestHandler<GetAllLeaveRequestsQuery, ApiResponse<PagedResult<LeavesReadDTO>>>
    {
        public async Task<ApiResponse<PagedResult<LeavesReadDTO>>> Handle(GetAllLeaveRequestsQuery request, CancellationToken cancellationToken)
        {
            var search = request.SearchTerm?.Trim();

            Expression<Func<LeaveEntity, bool>> filter = l =>
                (string.IsNullOrEmpty(search) ||
                    l.Employee.FirstName.Contains(search) ||
                    l.Employee.LastName.Contains(search) ||
                    l.LeaveType.Name.Contains(search)) &&
                (!request.Status.HasValue || l.Status == request.Status.Value) &&
                (!request.EmployeeId.HasValue || l.EmployeeId == request.EmployeeId.Value) &&
                (!request.LeaveTypeId.HasValue || l.LeaveTypeId == request.LeaveTypeId.Value);

            var (leaves, totalCount) = await unitOfWork._LeaveRepository.GetPagedAsync(
                pageNumber: request.PageNumber,
                pageSize: request.PageSize,
                filter: filter,
                sortBy: request.SortBy,
                isDescending: request.IsDescending,
                trackChanges: false,
                cancellationToken: cancellationToken,
                includes: new Expression<Func<LeaveEntity, object>>[]
                {
                    l => l.Employee,
                    l => l.LeaveType
                });

            var items = leaves.Select(l => new LeavesReadDTO
            {
                Id = l.Id,
                EmployeeId = l.EmployeeId,
                EmployeeName = l.Employee.FirstName + " " + l.Employee.LastName,
                LeaveType = l.LeaveType.Name,
                StartDate = l.StartDate,
                EndDate = l.EndDate,
                Status = l.Status,
                TotalWorkingDays = l.TotalDays
            }).ToList();

            var pagedResult = new PagedResult<LeavesReadDTO>
            {
                Items = items,
                PageNumber = request.PageNumber,
                PageSize = request.PageSize,
                TotalCount = totalCount
            };

            return ApiResponse<PagedResult<LeavesReadDTO>>.SuccessResponse(
                pagedResult,
                "Leave requests retrieved successfully");
        }
    }
}
