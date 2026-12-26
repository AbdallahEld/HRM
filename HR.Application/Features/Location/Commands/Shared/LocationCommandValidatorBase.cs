using FluentValidation;

namespace HR.Application.Features.Location.Commands.Shared
{
    public class LocationCommandValidatorBase <T> : AbstractValidator<T> where T : ILocationCommand
    {
        public LocationCommandValidatorBase()
        {
            When(x => !x.IsRemote, () =>
            {
                RuleFor(l => l.Address)
                    .NotEmpty().WithMessage("Address is required for on-site locations.")
                    .Must(a => a is null || a.Trim().Length >= 10)
                        .WithMessage("Address must be at least 10 characters long.")
                    .MaximumLength(500)
                        .WithMessage("Address cannot exceed 500 characters.");

                RuleFor(x => x.Lat)
                    .NotNull().WithMessage("Latitude is required for on-site locations.")
                    .InclusiveBetween(-90m, 90m)
                        .WithMessage("Latitude must be between -90 and 90.");

                RuleFor(x => x.Long)
                    .NotNull().WithMessage("Longitude is required for on-site locations.")
                    .InclusiveBetween(-180m, 180m)
                        .WithMessage("Longitude must be between -180 and 180.");
            });

        }
    }
}
