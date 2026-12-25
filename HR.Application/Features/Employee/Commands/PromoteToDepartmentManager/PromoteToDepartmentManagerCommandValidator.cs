using FluentValidation;

namespace HR.Application.Features.Employee.Commands.PromoteToDepartmentManager
{
    public class PromoteToDepartmentManagerCommandValidator : AbstractValidator<PromoteToDepartmentManagerCommand>
    {
        public PromoteToDepartmentManagerCommandValidator()
        {
            RuleFor(x => x.EmployeeId)
                .GreaterThan(0)
                .WithMessage("Employee ID must be greater than 0.");
        }
    }
}
