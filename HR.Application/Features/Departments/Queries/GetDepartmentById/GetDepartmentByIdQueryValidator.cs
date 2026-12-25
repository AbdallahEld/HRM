using FluentValidation;

namespace HR.Application.Features.Departments.Queries.GetDepartmentById
{
    public class GetDepartmentByIdQueryValidator : AbstractValidator<GetDepartmentByIdQuery>
    {
        public GetDepartmentByIdQueryValidator()
        {
            RuleFor(x => x.Id)
                .GreaterThan(0)
                .WithMessage("Department ID must be greater than 0.");
        }
    }
}
