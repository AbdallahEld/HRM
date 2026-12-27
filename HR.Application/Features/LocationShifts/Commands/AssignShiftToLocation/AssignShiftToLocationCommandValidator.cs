using FluentValidation;

namespace HR.Application.Features.LocationShifts.Commands.AssignShiftToLocation
{
    public class AssignShiftToLocationCommandValidator : AbstractValidator<AssignShiftToLocationCommand>
    {
        public AssignShiftToLocationCommandValidator()
        {
            RuleFor(x => x.ShiftId)
                .GreaterThan(0)
                .WithMessage("Shift ID must be greater than 0.");

            RuleFor(x => x.LocationId)
                .GreaterThan(0)
                .WithMessage("Location ID must be greater than 0.");
        }
    }
}
