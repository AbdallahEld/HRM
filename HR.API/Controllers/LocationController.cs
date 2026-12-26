using HR.Application.Features.Location.Commands.CreateLocation;
using HR.Application.Features.Location.Commands.DeleteLocation;
using HR.Application.Features.Location.Commands.UpdateLocation;
using HR.Application.Features.Location.DTOs;
using HR.Application.Features.Location.Queries.GetAllLocations;
using HR.Application.Features.Location.Queries.GetLocationById;
using HR.Application.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HR.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class LocationController (
        IMediator mediator) : ControllerBase
    {
        [HttpGet]
        [Authorize(Roles = "HRManager,SystemAdmin")]
        public async Task<ActionResult> GetAll([FromQuery] GetAllLocationsQuery query)
        {
            var locations = await mediator.Send(query);
            return Ok(ApiResponse<IEnumerable<LocationReadDTO>>.SuccessResponse(locations, "Locations retrieved successfully"));
        }

        [HttpGet("{id:int}")]
        [Authorize(Roles = "HRManager,SystemAdmin")]
        public async Task<ActionResult> GetById([FromRoute] int id)
        {
            var location = await mediator.Send(new GetLocationByIdQuery(id));
            return Ok(ApiResponse<LocationReadDTO>.SuccessResponse(location, "Location retrieved successfully"));
        }

        [HttpPost]
        [Authorize(Roles = "HRManager,SystemAdmin")]
        public async Task<IActionResult> Create([FromBody] CreateLocationCommand command, CancellationToken cancellationToken)
        {
            var response = await mediator.Send(command, cancellationToken);
            if (!response.Success)
            {
                return BadRequest(response);
            }

            return Ok(response);
        }

        [HttpPatch("{id:int}")]
        [Authorize(Roles = "HRManager,SystemAdmin")]
        public async Task<IActionResult> Update([FromRoute] int id, [FromBody] UpdateLocationCommand command, CancellationToken cancellationToken)
        {
            command.Id = id;

            var response = await mediator.Send(command, cancellationToken);
            if (!response.Success)
            {
                return BadRequest(response);
            }

            return Ok(response);
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = "HRManager,SystemAdmin")]

        public async Task<IActionResult> Delete([FromRoute] int id, CancellationToken cancellationToken)
        {
            var response = await mediator.Send(new DeleteLocationCommand(id), cancellationToken);
            if (!response.Success)
            {
                return BadRequest(response);
            }

            return NoContent();
        }
    }
}
