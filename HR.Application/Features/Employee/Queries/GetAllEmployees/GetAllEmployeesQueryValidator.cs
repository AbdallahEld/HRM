using FluentValidation;

namespace HR.Application.Features.Employee.Queries.GetAllEmployees
{
    public class GetAllEmployeesQueryValidator : AbstractValidator<GetAllEmployeesQuery>
    {
        private static readonly string[] AllowedSortColumns =
            { "Id", "FirstName", "LastName", "HireDate", "Position", "DepartmentId", "BaseSalary" };

        public GetAllEmployeesQueryValidator()
        {
            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1)
                .WithMessage("Page number must be at least 1.");

            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, 100)
                .WithMessage("Page size must be between 1 and 100.");

            RuleFor(x => x.DepartmentId)
                .GreaterThan(0)
                .When(x => x.DepartmentId.HasValue)
                .WithMessage("Department ID must be greater than 0.");

            RuleFor(x => x.EmploymentStatus)
                .IsInEnum()
                .When(x => x.EmploymentStatus.HasValue)
                .WithMessage("Invalid employment status.");

            RuleFor(x => x.EmploymentType)
                .IsInEnum()
                .When(x => x.EmploymentType.HasValue)
                .WithMessage("Invalid employment type.");

            RuleFor(x => x.SortBy)
                .Must(sortBy => AllowedSortColumns.Contains(sortBy!, StringComparer.OrdinalIgnoreCase))
                .When(x => !string.IsNullOrWhiteSpace(x.SortBy))
                .WithMessage($"SortBy must be one of: {string.Join(", ", AllowedSortColumns)}.");
        }
    }
}
