using FluentValidation;
using HR.Application.Features.Location.Commands.Shared;

namespace HR.Application.Features.Location.Commands.UpdateLocation
{
    public class UpdateLocationCommandValidator : LocationCommandValidatorBase<UpdateLocationCommand>
    {
        public UpdateLocationCommandValidator()
        {
            RuleFor(x => x.Id)
                .GreaterThan(0)
                .WithMessage("Location ID must be greater than 0.");
        }
    }
}
