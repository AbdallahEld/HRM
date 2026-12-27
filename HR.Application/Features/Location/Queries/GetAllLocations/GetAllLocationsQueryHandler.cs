using HR.Application.Features.Location.DTOs;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.Location.Queries.GetAllLocations
{
    public class GetAllLocationsQueryHandler (
        IUnitOfWork unitOfWork) : IRequestHandler<GetAllLocationsQuery, ApiResponse<IEnumerable<LocationReadDTO>>>
    {
        public async Task<ApiResponse<IEnumerable<LocationReadDTO>>> Handle(GetAllLocationsQuery request, CancellationToken cancellationToken)
        {
            var locations = await unitOfWork._LocationRepository.GetAllAsync(
                 sortBy: nameof(Domain.Data.Entities.Location.Id),
                 trackChanges: false,
                 cancellationToken: cancellationToken);

            var locationDTOs = locations.Select(location => new LocationReadDTO
            {
                Id = location.Id,
                IsRemote = location.IsRemote,
                Address = location.Address,
                Lat = location.Lat,
                Long = location.Long
            }).ToList();

            return ApiResponse<IEnumerable<LocationReadDTO>>.SuccessResponse(locationDTOs, "Locations retrieved successfully");
        }
    }
}
