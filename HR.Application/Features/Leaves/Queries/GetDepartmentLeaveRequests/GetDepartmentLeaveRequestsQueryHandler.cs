using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Leave.DTOs;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;
using System.Linq.Expressions;
using LeaveEntity = HR.Domain.Data.Entities.Leave;

namespace HR.Application.Features.Leave.Queries.GetDepartmentLeaveRequests
{
    public class GetDepartmentLeaveRequestsQueryHandler (
        IUnitOfWork unitOfWork) : IRequestHandler<GetDepartmentLeaveRequestsQuery, ApiResponse<PagedResult<LeavesReadDTO>>>
    {
        public async Task<ApiResponse<PagedResult<LeavesReadDTO>>> Handle(GetDepartmentLeaveRequestsQuery request, CancellationToken cancellationToken)
        {
            var employee = await unitOfWork._EmployeeRepository.GetByIdAsync(request.ManagerId, cancellationToken);
            if (employee == null)
            {
                throw new NotFoundException(nameof(HR.Domain.Data.Entities.Employee), request.ManagerId);
            }

            var departmentId = employee.DepartmentId;
            var search = request.SearchTerm?.Trim();

            Expression<Func<LeaveEntity, bool>> filter = l =>
                l.Employee.DepartmentId == departmentId &&
                (string.IsNullOrEmpty(search) ||
                    l.Employee.FirstName.Contains(search) ||
                    l.Employee.LastName.Contains(search) ||
                    l.LeaveType.Name.Contains(search)) &&
                (!request.Status.HasValue || l.Status == request.Status.Value) &&
                (!request.LeaveTypeId.HasValue || l.LeaveTypeId == request.LeaveTypeId.Value);

            var (leaveRequests, totalCount) = await unitOfWork._LeaveRepository.GetPagedAsync(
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

            var items = leaveRequests.Select(l => new LeavesReadDTO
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
                "Department leave requests retrieved successfully");
        }
    }
}
