using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Leave.Services.ValidateLeaveBalance;
using HR.Application.Features.Leave.Services.ValidateNoOverlap;
using HR.Application.Features.Leave.Services.ValidatePastDate;
using HR.Application.Shared;
using HR.Domain.Data.Entities;
using HR.Domain.Data.Entities.Enums;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.Leave.Commands.SubmitLeaveRequest
{
    public class SubmitLeaveRequestCommandHandler(
        IUnitOfWork unitOfWork,
        INoOverlapChecker noOverlapChecker,
        ILeaveBalanceChecker leaveBalanceChecker,
        IPastDateChecker pastDateChecker) : IRequestHandler<SubmitLeaveRequestCommand, ApiResponse<string>>
    {
        public async Task<ApiResponse<string>> Handle(SubmitLeaveRequestCommand request, CancellationToken cancellationToken)
        {
            var leaveType = await unitOfWork._LeaveTypeRepository.GetAsync(
                lt => lt.Id == request.LeaveTypeId,
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (leaveType == null)
            {
                throw new NotFoundException(nameof(LeaveType), request.LeaveTypeId);
            }

            var existingLeaves = await unitOfWork._LeaveRepository.GetAllAsync(
                filter: leave => leave.EmployeeId == request.EmployeeId
                              && leave.Status != LeaveStatus.Rejected,
                trackChanges: false,
                cancellationToken: cancellationToken);

            var overlapResult = noOverlapChecker.ValidateNoOverlap(request.StartDate, request.EndDate, existingLeaves);
            if (!overlapResult.Success)
            {
                return ApiResponse<string>.FailureResponse(overlapResult.Errors);
            }

            var requestedDays = 0;
            for (var date = request.StartDate; date <= request.EndDate; date = date.AddDays(1))
            {
                if (date.DayOfWeek != DayOfWeek.Friday)
                {
                    requestedDays++;
                }
            }

            if (requestedDays == 0)
            {
                return ApiResponse<string>.FailureResponse(new List<string>
                {
                    "Leave request must include at least one working day."
                });
            }

            var balanceResult = await leaveBalanceChecker.ValidateLeaveBalanceAsync(
                request.LeaveTypeId,
                requestedDays,
                request.EmployeeId,
                request.StartDate.Year,
                cancellationToken);

            if (!balanceResult.Success)
            {
                return ApiResponse<string>.FailureResponse(balanceResult.Errors);
            }

            var pastDateResult = pastDateChecker.ValidatePastDate(request.StartDate, leaveType.Name);
            if (!pastDateResult.Success)
            {
                return ApiResponse<string>.FailureResponse(pastDateResult.Errors);
            }

            var leaveRequest = new Domain.Data.Entities.Leave
            {
                EmployeeId = request.EmployeeId,
                LeaveTypeId = request.LeaveTypeId,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Reason = request.Reason,
                Status = LeaveStatus.Pending,
                TotalDays = requestedDays
            };

            await unitOfWork._LeaveRepository.AddAsync(leaveRequest);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return ApiResponse<string>.SuccessResponse("Leave request submitted successfully.");
        }
    }
}
