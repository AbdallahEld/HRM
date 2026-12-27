using HR.Application.Features.Location.DTOs;
using HR.Application.Shared;
using MediatR;

namespace HR.Application.Features.Location.Queries.GetAllLocations
{
    public class GetAllLocationsQuery : IRequest <ApiResponse<IEnumerable<LocationReadDTO>>>
    {
    }
}
