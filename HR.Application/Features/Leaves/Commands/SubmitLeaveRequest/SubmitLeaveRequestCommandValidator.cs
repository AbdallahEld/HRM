using FluentValidation;

namespace HR.Application.Features.Leave.Commands.SubmitLeaveRequest
{
    public class SubmitLeaveRequestCommandValidator : AbstractValidator<SubmitLeaveRequestCommand>
    {
        public SubmitLeaveRequestCommandValidator()
        {
            RuleFor(l => l.EmployeeId)
                .GreaterThan(0).WithMessage("Employee ID must be greater than 0.");

            RuleFor(l => l.LeaveTypeId)
                .GreaterThan(0).WithMessage("Leave type ID must be greater than 0.");

            RuleFor(l => l.StartDate)
                .NotEmpty().WithMessage("Start date is required.")
                .LessThanOrEqualTo(l => l.EndDate).WithMessage("Start date must be before or equal to end date.");

            RuleFor(l => l.EndDate)
                .NotEmpty().WithMessage("End date is required.")
                .GreaterThanOrEqualTo(l => l.StartDate).WithMessage("End date must be after or equal to start date.");

            RuleFor(l => l.Reason)
                .NotEmpty().WithMessage("Reason is required.")
                .MaximumLength(500).WithMessage("Reason cannot exceed 500 characters.");
        }
    }
}
