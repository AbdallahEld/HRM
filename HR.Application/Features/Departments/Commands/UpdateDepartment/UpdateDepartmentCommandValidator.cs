using FluentValidation;

namespace HR.Application.Features.Departments.Commands.UpdateDepartment
{
    public class UpdateDepartmentCommandValidator : AbstractValidator<UpdateDepartmentCommand>
    {
        public UpdateDepartmentCommandValidator()
        {
            RuleFor(x => x.Id)
                .NotEqual(0).WithMessage("Department id cannot be 0.");

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Department name is required")
                .MaximumLength(100).WithMessage("Department name cannot exceed 100 characters.");

            RuleFor(x => x.ManagerId)
                .GreaterThan(0).When(x => x.ManagerId.HasValue).WithMessage("Manager ID must be greater than 0.");

            RuleFor(x => x.CostCenter)
                .NotEmpty().WithMessage("Cost center is required")
                .MaximumLength(30).WithMessage("Department cost center cannot exceed 30 characters.");

            RuleFor(x => x.HeadCount)
                .GreaterThanOrEqualTo(0).WithMessage("Department headcount cannot be less than 0.");

            RuleFor(x => x.ParentDepartmentId)
                .GreaterThan(0)
                .When(x => x.ParentDepartmentId.HasValue)
                .WithMessage("Parent department ID must be greater than 0.");

            RuleFor(x => x)
                .Must(x => !x.ParentDepartmentId.HasValue || x.ParentDepartmentId.Value != x.Id)
                .WithName("ParentDepartmentId")
                .WithMessage("A department cannot be its own parent.");


        }
    }
}
