using HR.Application.ExceptionHandling.Exceptions;
using HR.Domain.Events.Employee;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.EmployeeLeaveBalance.Handlers
{
    public class DeductLeaveBalanceHandler (
        IUnitOfWork unitOfWork) : INotificationHandler<EmployeeLeaveApproved>
    {
        public async Task Handle(EmployeeLeaveApproved notification, CancellationToken cancellationToken)
        {
            var leave = notification.EmployeeLeave;
            var leaveYear = leave.StartDate.Year;

            var employeeLeaveBalance = await unitOfWork._EmployeeLeaveBalanceRepository.GetAsync(
                lb => lb.EmployeeId == leave.EmployeeId &&
                lb.LeaveTypeId == leave.LeaveTypeId &&
                lb.Year == leaveYear,
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (employeeLeaveBalance == null)
            {
                throw new NotFoundException($"Leave balance for Employee {leave.EmployeeId}, LeaveType {leave.LeaveTypeId}, Year {leaveYear} was not found.");
            }

            var remainingDays = employeeLeaveBalance.TotalAllocatedDays - employeeLeaveBalance.UsedDays;
            if (leave.TotalDays > remainingDays)
            {
                throw new InvalidOperationException($"Insufficient leave balance. Remaining: {remainingDays} days, Requested: {leave.TotalDays} days.");
            }

            employeeLeaveBalance.UsedDays += leave.TotalDays;

            unitOfWork._EmployeeLeaveBalanceRepository.UpdateAsync(employeeLeaveBalance);
            await unitOfWork.SaveChangesAsync();
        }
    }
}
