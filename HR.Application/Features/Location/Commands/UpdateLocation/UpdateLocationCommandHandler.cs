using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.Location.Commands.UpdateLocation
{
    public class UpdateLocationCommandHandler(
        IUnitOfWork unitOfWork) : IRequestHandler<UpdateLocationCommand, ApiResponse<int>>
    {
        public async Task<ApiResponse<int>> Handle(UpdateLocationCommand request, CancellationToken cancellationToken)
        {
            var location = await unitOfWork._LocationRepository.GetByIdAsync(request.Id, cancellationToken);
            if (location == null)
            {
                throw new NotFoundException(nameof(Domain.Data.Entities.Location), request.Id);
            }

            location.IsRemote = request.IsRemote;
            location.Address = request.IsRemote ? null : request.Address?.Trim();
            location.Lat = request.IsRemote ? null : request.Lat;
            location.Long = request.IsRemote ? null : request.Long;

            unitOfWork._LocationRepository.UpdateAsync(location);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return ApiResponse<int>.SuccessResponse(location.Id, $"Location with Id: {location.Id} successfully updated");
        }
    }
}
