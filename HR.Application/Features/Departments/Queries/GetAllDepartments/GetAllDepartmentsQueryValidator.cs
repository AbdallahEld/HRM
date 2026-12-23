using FluentValidation;
using System;
using System.Collections.Generic;
using System.Text;

namespace HR.Application.Features.Departments.Queries.GetAllDepartments
{
    internal class GetAllDepartmentsQueryValidator : AbstractValidator<GetAllDepartmentsQuery>
    {
        private static readonly string[] AllowedSortColumns = { "Id", "Name", "CostCenter", "HeadCount" };

        public GetAllDepartmentsQueryValidator()
        {
            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1)
                .WithMessage("Page number must be at least 1.");

            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, 100)
                .WithMessage("Page size must be between 1 and 100.");

            RuleFor(x => x.ParentDepartmentId)
                .GreaterThan(0)
                .When(x => x.ParentDepartmentId.HasValue)
                .WithMessage("Parent department ID must be greater than 0.");

            RuleFor(x => x.SortBy)
                .Must(sortBy => AllowedSortColumns.Contains(sortBy!, StringComparer.OrdinalIgnoreCase))
                .When(x => !string.IsNullOrWhiteSpace(x.SortBy))
                .WithMessage($"SortBy must be one of: {string.Join(", ", AllowedSortColumns)}.");
        }
    }
}
