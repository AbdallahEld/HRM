using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Shared;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.LeaveTypes.Commands.UpdateLeaveType
{
    public class UpdateLeaveTypeCommandHandler (
        IUnitOfWork unitOfWork) : IRequestHandler<UpdateLeaveTypeCommand, ApiResponse<int>>
    {
        public async Task<ApiResponse<int>> Handle(UpdateLeaveTypeCommand request, CancellationToken cancellationToken)
        {
            var leaveType = await unitOfWork._LeaveTypeRepository.GetByIdAsync(request.Id, cancellationToken);
            if (leaveType == null)
            {
                throw new NotFoundException(nameof(LeaveType), request.Id);
            }

            var normalizedName = request.Name.Trim();

            var duplicate = await unitOfWork._LeaveTypeRepository.GetAsync(
                lt => lt.Id != request.Id && lt.Name.ToLower() == normalizedName.ToLower(),
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (duplicate != null)
            {
                return ApiResponse<int>.FailureResponse(
                    new List<string> { $"Leave type '{normalizedName}' already exists." },
                    "Update failed");
            }

            leaveType.Name = normalizedName;
            leaveType.MaxDaysPerYear = request.MaxDaysPerYear;
            leaveType.IsPaid = request.IsPaid;
            leaveType.CarryOverAllowed = request.CarryOverAllowed;
            leaveType.RequiresApproval = request.RequiresApproval;

            unitOfWork._LeaveTypeRepository.UpdateAsync(leaveType);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return ApiResponse<int>.SuccessResponse(leaveType.Id, "Leave type updated successfully");
        }
    }
}
