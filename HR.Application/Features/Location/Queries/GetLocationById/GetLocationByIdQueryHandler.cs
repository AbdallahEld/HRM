using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Location.DTOs;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.Location.Queries.GetLocationById
{
    public class GetLocationByIdQueryHandler (
        IUnitOfWork unitOfWork): IRequestHandler<GetLocationByIdQuery, ApiResponse<LocationReadDTO>>
    {
        public async Task<ApiResponse<LocationReadDTO>> Handle(GetLocationByIdQuery request, CancellationToken cancellationToken)
        {
            var location = await unitOfWork._LocationRepository.GetAsync(
                l => l.Id == request.Id,
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (location == null)
            {
                throw new NotFoundException(nameof(Domain.Data.Entities.Location), request.Id);
            }

            var locationReadDTO = new LocationReadDTO
            {
                Id = location.Id,
                IsRemote = location.IsRemote,
                Address = location.Address,
                Lat = location.Lat,
                Long = location.Long
            };

            return ApiResponse<LocationReadDTO>.SuccessResponse(locationReadDTO, "Location retrieved successfully");
        }
    }
}
