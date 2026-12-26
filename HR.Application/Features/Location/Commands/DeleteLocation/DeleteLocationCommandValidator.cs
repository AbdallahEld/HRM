using FluentValidation;

namespace HR.Application.Features.Location.Commands.DeleteLocation
{
    public class DeleteLocationCommandValidator : AbstractValidator<DeleteLocationCommand>
    {
        public DeleteLocationCommandValidator()
        {
            RuleFor(x => x.Id)
                .GreaterThan(0)
                .WithMessage("Location ID must be greater than 0.");
        }
    }
}
