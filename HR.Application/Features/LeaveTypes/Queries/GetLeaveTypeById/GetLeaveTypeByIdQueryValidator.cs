using FluentValidation;

namespace HR.Application.Features.LeaveTypes.Queries.GetLeaveTypeById
{
    public class GetLeaveTypeByIdQueryValidator : AbstractValidator<GetLeaveTypeByIdQuery>
    {
        public GetLeaveTypeByIdQueryValidator()
        {
            RuleFor(x => x.Id)
                .GreaterThan(0)
                .WithMessage("Leave type ID must be greater than 0.");
        }
    }
}
