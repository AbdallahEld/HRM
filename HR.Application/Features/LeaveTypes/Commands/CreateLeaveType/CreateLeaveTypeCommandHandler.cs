using HR.Application.Shared;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.LeaveTypes.Commands.CreateLeaveType
{
    public class CreateLeaveTypeCommandHandler (
        IUnitOfWork unitOfWork) : IRequestHandler<CreateLeaveTypeCommand, ApiResponse<int>>
    {
        public async Task<ApiResponse<int>> Handle(CreateLeaveTypeCommand request, CancellationToken cancellationToken)
        {
            var normalizedName = request.Name.Trim();

            var existingLeaveType = await unitOfWork._LeaveTypeRepository.GetAsync(
                lt => lt.Name.ToLower() == normalizedName.ToLower(),
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (existingLeaveType != null)
            {
                return ApiResponse<int>.FailureResponse(
                    new List<string> { $"Leave type '{normalizedName}' already exists." },
                    "Create failed");
            }

            var leaveType = new LeaveType
            {
                Name = normalizedName,
                MaxDaysPerYear = request.MaxDaysPerYear,
                IsPaid = request.IsPaid,
                CarryOverAllowed = request.CarryOverAllowed,
                RequiresApproval = request.RequiresApproval
            };

            await unitOfWork._LeaveTypeRepository.AddAsync(leaveType);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return ApiResponse<int>.SuccessResponse(leaveType.Id, "Leave type created successfully");
        }
    }
}
