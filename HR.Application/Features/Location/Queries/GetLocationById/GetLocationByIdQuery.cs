using HR.Application.Features.Location.DTOs;
using HR.Application.Shared;
using MediatR;

namespace HR.Application.Features.Location.Queries.GetLocationById
{
    public class GetLocationByIdQuery(int id) : IRequest<ApiResponse<LocationReadDTO>>
    {
        public int Id { get; } = id;
    }
}
