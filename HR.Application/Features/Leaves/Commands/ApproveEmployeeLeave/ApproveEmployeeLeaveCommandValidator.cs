using FluentValidation;

namespace HR.Application.Features.Leaves.Commands.ApproveEmployeeLeave
{
    public class ApproveEmployeeLeaveCommandValidator : AbstractValidator<ApproveEmployeeLeaveCommand>
    {
        public ApproveEmployeeLeaveCommandValidator()
        {
            RuleFor(x => x.LeaveId)
                .GreaterThan(0)
                .WithMessage("Leave ID must be greater than 0.");

            RuleFor(x => x.ManagerId)
                .GreaterThan(0)
                .WithMessage("Manager ID must be greater than 0.");
        }
    }
}
