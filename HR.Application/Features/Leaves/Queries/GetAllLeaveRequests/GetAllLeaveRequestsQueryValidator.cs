using FluentValidation;

namespace HR.Application.Features.Leaves.Queries.GetAllLeaveRequests
{
    public class GetAllLeaveRequestsQueryValidator : AbstractValidator<GetAllLeaveRequestsQuery>
    {
        private static readonly string[] AllowedSortColumns =
            { "Id", "StartDate", "EndDate", "Status", "TotalDays" };

        public GetAllLeaveRequestsQueryValidator()
        {
            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1)
                .WithMessage("Page number must be at least 1.");

            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, 100)
                .WithMessage("Page size must be between 1 and 100.");

            RuleFor(x => x.EmployeeId)
                .GreaterThan(0)
                .When(x => x.EmployeeId.HasValue)
                .WithMessage("Employee ID must be greater than 0.");

            RuleFor(x => x.LeaveTypeId)
                .GreaterThan(0)
                .When(x => x.LeaveTypeId.HasValue)
                .WithMessage("Leave type ID must be greater than 0.");

            RuleFor(x => x.Status)
                .IsInEnum()
                .When(x => x.Status.HasValue)
                .WithMessage("Invalid leave status.");

            RuleFor(x => x.SortBy)
                .Must(sortBy => AllowedSortColumns.Contains(sortBy!, StringComparer.OrdinalIgnoreCase))
                .When(x => !string.IsNullOrWhiteSpace(x.SortBy))
                .WithMessage($"SortBy must be one of: {string.Join(", ", AllowedSortColumns)}.");
        }
    }
}
