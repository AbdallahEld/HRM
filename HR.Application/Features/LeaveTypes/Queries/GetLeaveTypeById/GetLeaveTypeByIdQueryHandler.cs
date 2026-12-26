using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.LeaveTypes.DTOs;
using HR.Application.Shared;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.LeaveTypes.Queries.GetLeaveTypeById
{
    public class GetLeaveTypeByIdQueryHandler(
        IUnitOfWork unitOfWork) : IRequestHandler<GetLeaveTypeByIdQuery, ApiResponse<LeaveTypeReadDTO>>
    {
        public async Task<ApiResponse<LeaveTypeReadDTO>> Handle(GetLeaveTypeByIdQuery request, CancellationToken cancellationToken)
        {
            var leaveType = await unitOfWork._LeaveTypeRepository.GetAsync(
                lt => lt.Id == request.Id,
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (leaveType == null)
            {
                throw new NotFoundException(nameof(LeaveType), request.Id);
            }

            var leaveTypeDTO = new LeaveTypeReadDTO
            {
                Id = leaveType.Id,
                Name = leaveType.Name,
                MaxDaysPerYear = leaveType.MaxDaysPerYear,
                IsPaid = leaveType.IsPaid,
                CarryOverAllowed = leaveType.CarryOverAllowed,
                RequiresApproval = leaveType.RequiresApproval
            };

            return ApiResponse<LeaveTypeReadDTO>.SuccessResponse(
                leaveTypeDTO,
                "Leave type retrieved successfully");
        }
    }
}
