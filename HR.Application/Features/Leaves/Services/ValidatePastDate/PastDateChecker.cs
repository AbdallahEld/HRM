using HR.Application.Shared;

namespace HR.Application.Features.Leave.Services.ValidatePastDate
{
    public class PastDateChecker(TimeProvider timeProvider) : IPastDateChecker
    {
        public ApiResponse<string> ValidatePastDate(DateOnly startDate, string leaveTypeName)
        {
            var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

            if (startDate < today && !string.Equals(leaveTypeName, "Sick Leave", StringComparison.OrdinalIgnoreCase))
            {
                return ApiResponse<string>.FailureResponse(new List<string>
                {
                    "The requested leave start date is in the past and cannot be approved."
                });
            }

            return ApiResponse<string>.SuccessResponse("Leave start date is valid.");
        }
    }
}