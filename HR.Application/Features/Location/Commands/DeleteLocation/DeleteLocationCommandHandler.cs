using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.Location.Commands.DeleteLocation
{
    public class DeleteLocationCommandHandler (
        IUnitOfWork unitOfWork) : IRequestHandler<DeleteLocationCommand ,ApiResponse<int>>
    {
        public async Task<ApiResponse<int>> Handle(DeleteLocationCommand request, CancellationToken cancellationToken)
        {
            var location = await unitOfWork._LocationRepository.GetByIdAsync(request.Id, cancellationToken);
            if (location == null)
            {
                throw new NotFoundException(nameof(Domain.Data.Entities.Location), request.Id);
            }

            var hasAttendances = await unitOfWork._AttendanceRepository.GetAsync(
                a => a.LocationId == request.Id,
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (hasAttendances != null)
            {
                return ApiResponse<int>.FailureResponse(
                    new List<string> { "Cannot delete location because it is referenced by existing attendance records." },
                    "Delete operation failed");
            }

            var hasLocationShifts = await unitOfWork._LocationShiftsRepositroy.GetAsync(
                ls => ls.LocationId == request.Id,
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (hasLocationShifts != null)
            {
                return ApiResponse<int>.FailureResponse(
                    new List<string> { "Cannot delete location because it has assigned shifts." },
                    "Delete operation failed");
            }

            unitOfWork._LocationRepository.DeleteAsync(location);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return ApiResponse<int>.SuccessResponse(request.Id, "Location deleted successfully");
        }
    }
}
