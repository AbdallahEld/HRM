using HR.Application.Shared;
using HR.Domain.Data.Entities.Enums;
using HR.Domain.UnitOfWork;

namespace HR.Application.Features.Leave.Services.ValidateLeaveBalance
{
    public class LeaveBalanceChecker (
        IUnitOfWork unitOfWork) : ILeaveBalanceChecker
    {

        public async Task<ApiResponse<string>> ValidateLeaveBalanceAsync(int leaveTypeId, int requestedDays, int employeeId, int year, CancellationToken cancellationToken)
        {
            var leaveBalance = await unitOfWork._EmployeeLeaveBalanceRepository
                .GetAsync(
                filter:b => b.EmployeeId == employeeId 
                         && b.LeaveTypeId == leaveTypeId
                         && b.Year == year,
                trackChanges: false,
                cancellationToken);

            if (leaveBalance == null)
            {
                return ApiResponse<string>.FailureResponse(new List<string>
                {
                    "Leave balance not found for the specified leave type."
                });
            }

            var pendingLeaves = await unitOfWork._LeaveRepository.GetAllAsync(
                filter: l => l.EmployeeId == employeeId
                          && l.LeaveTypeId == leaveTypeId
                          && l.Status == LeaveStatus.Pending
                          && l.StartDate.Year == year,
                trackChanges: false,
                cancellationToken: cancellationToken);

            var pendingDays = pendingLeaves.Sum(l => l.TotalDays);
            var remainingBalance = leaveBalance.TotalAllocatedDays - leaveBalance.UsedDays - pendingDays;

            if (requestedDays > remainingBalance)
            {
                return ApiResponse<string>.FailureResponse(new List<string>
                {
                    $"Insufficient leave balance. You have {remainingBalance} days remaining for this leave type."
                });
            }

            return ApiResponse<string>.SuccessResponse("Leave balance is sufficient.");
        }
    }
}
