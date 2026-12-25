using HR.Application.Features.Leave.DTOs;
using HR.Application.Shared;
using HR.Domain.Data.Entities.Enums;
using MediatR;

namespace HR.Application.Features.Leaves.Queries.GetAllLeaveRequests
{
    public class GetAllLeaveRequestsQuery : IRequest<ApiResponse<PagedResult<LeavesReadDTO>>>
    {
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public string? SearchTerm { get; set; }
        public LeaveStatus? Status { get; set; }
        public int? EmployeeId { get; set; }
        public int? LeaveTypeId { get; set; }
        public string? SortBy { get; set; } = "Id";
        public bool IsDescending { get; set; } = false;
    }
}
