using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Shared;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.LeaveTypes.Commands.DeleteLeaveType
{
    public class DeleteLeaveTypeCommandHandler (
        IUnitOfWork unitOfWork) : IRequestHandler<DeleteLeaveTypeCommand, ApiResponse<int>>
    {
        public async Task<ApiResponse<int>> Handle(DeleteLeaveTypeCommand request, CancellationToken cancellationToken)
        {
            var leaveType = await unitOfWork._LeaveTypeRepository.GetByIdAsync(request.Id, cancellationToken);
            if (leaveType == null)
            {
                throw new NotFoundException(nameof(LeaveType), request.Id);
            }

            var hasLeaves = await unitOfWork._LeaveRepository.GetAsync(
                l => l.LeaveTypeId == request.Id,
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (hasLeaves != null)
            {
                return ApiResponse<int>.FailureResponse(
                    new List<string> { "Cannot delete leave type because it is referenced by existing leave requests." },
                    "Delete operation failed");
            }

            var hasBalances = await unitOfWork._EmployeeLeaveBalanceRepository.GetAsync(
                b => b.LeaveTypeId == request.Id,
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (hasBalances != null)
            {
                return ApiResponse<int>.FailureResponse(
                    new List<string> { "Cannot delete leave type because it is referenced by existing leave balances." },
                    "Delete operation failed");
            }

            unitOfWork._LeaveTypeRepository.DeleteAsync(leaveType);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return ApiResponse<int>.SuccessResponse(request.Id, "Leave type deleted successfully");
        }
    }
}
