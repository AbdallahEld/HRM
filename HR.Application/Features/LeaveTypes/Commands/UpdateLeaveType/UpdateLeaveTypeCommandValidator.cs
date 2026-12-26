using FluentValidation;
using HR.Application.Features.LeaveTypes.Commands.Shared;

namespace HR.Application.Features.LeaveTypes.Commands.UpdateLeaveType
{
    public class UpdateLeaveTypeCommandValidator : LeaveTypeCommandValidatorBase<UpdateLeaveTypeCommand>
    {
        public UpdateLeaveTypeCommandValidator()
        {
            RuleFor(x => x.Id)
                .GreaterThan(0)
                .WithMessage("Leave type ID must be greater than 0.");
        }
    }
}
