using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Leaves.Services.ValidateActualManager;
using HR.Application.Shared;
using HR.Domain.Data.Entities.Enums;
using HR.Domain.Events.Employee;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.Leaves.Commands.ApproveEmployeeLeave
{
    public class ApproveEmployeeLeaveCommandHandler (
        IUnitOfWork unitOfWork,
        IValidateActualManager validateActualManager,
        IMediator mediator,
        TimeProvider timeProvider) : IRequestHandler<ApproveEmployeeLeaveCommand, ApiResponse<string>>
    {
        public async Task<ApiResponse<string>> Handle(ApproveEmployeeLeaveCommand request, CancellationToken cancellationToken)
        {
            var leave = await unitOfWork._LeaveRepository.GetByIdAsync(request.LeaveId, cancellationToken);
            if (leave == null)
            {
                throw new NotFoundException(nameof(HR.Domain.Data.Entities.Leave), request.LeaveId);
            }

            if (leave.Status != LeaveStatus.Pending)
            {
                return ApiResponse<string>.FailureResponse(new List<string>
                {
                    "Leave request is not pending and cannot be approved."
                });
            }

            var valResult = await validateActualManager.ValidateManager(request.ManagerId, leave.EmployeeId, cancellationToken);
            if (!valResult.Success)
            {
                return valResult;
            }

            await unitOfWork.BeginTransactionAsync(cancellationToken);

            try
            {
                leave.Status = LeaveStatus.Approved;
                leave.ApprovedAt = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
                leave.ApproverId = request.ManagerId;

                unitOfWork._LeaveRepository.UpdateAsync(leave);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                await mediator.Publish(new EmployeeLeaveApproved(leave), cancellationToken);

                await unitOfWork.CommitTransactionAsync(cancellationToken);

                return ApiResponse<string>.SuccessResponse("Leave request approved successfully.");
            }
            catch
            {
                await unitOfWork.RollbackTransactionAsync(cancellationToken);
                throw;
            }
        }
    }
}
