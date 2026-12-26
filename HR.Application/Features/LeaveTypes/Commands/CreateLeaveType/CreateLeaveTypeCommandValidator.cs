using FluentValidation;
using HR.Application.Features.LeaveTypes.Commands.Shared;

namespace HR.Application.Features.LeaveTypes.Commands.CreateLeaveType
{
    public class CreateLeaveTypeCommandValidator : LeaveTypeCommandValidatorBase<CreateLeaveTypeCommand>
    {
        public CreateLeaveTypeCommandValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Name is required.")
                .MaximumLength(50).WithMessage("Name cannot exceed 50 characters.");

            RuleFor(x => x.MaxDaysPerYear)
                .InclusiveBetween(1, 365).WithMessage("Max days per year must be between 1 and 365.");
        }

    }
}
