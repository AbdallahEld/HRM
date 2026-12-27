using FluentValidation;

namespace HR.Application.Features.Location.Queries.GetLocationById
{
    public class GetLocationByIdQueryValidator : AbstractValidator<GetLocationByIdQuery>
    {
        public GetLocationByIdQueryValidator()
        {
            RuleFor(x => x.Id)
                .GreaterThan(0)
                .WithMessage("Location ID must be greater than 0.");
        }
    }
}
