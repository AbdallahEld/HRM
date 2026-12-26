using HR.Application.Features.Leave.DTOs;
using HR.Application.Shared;
using HR.Domain.Data.Entities.Enums;
using MediatR;
using System.Text.Json.Serialization;

namespace HR.Application.Features.Leave.Queries.GetDepartmentLeaveRequests
{
    public class GetDepartmentLeaveRequestsQuery : IRequest<ApiResponse<PagedResult<LeavesReadDTO>>>
    {
        [JsonIgnore]
        public int ManagerId { get; set; }

        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public string? SearchTerm { get; set; }
        public LeaveStatus? Status { get; set; }
        public int? LeaveTypeId { get; set; }
        public string? SortBy { get; set; } = "Id";
        public bool IsDescending { get; set; } = false;
    }
}
