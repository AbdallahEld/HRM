using HR.Application.Features.LeaveTypes.Commands.CreateLeaveType;
using HR.Application.Features.LeaveTypes.Commands.DeleteLeaveType;
using HR.Application.Features.LeaveTypes.Commands.UpdateLeaveType;
using HR.Application.Features.LeaveTypes.Queries.GetAllLeaveTypes;
using HR.Application.Features.LeaveTypes.Queries.GetLeaveTypeById;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HR.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class LeaveTypeController(
        IMediator mediator) : ControllerBase
    {
        [Authorize(Roles = "HRManager,SystemAdmin")]
        [HttpGet]
        public async Task<ActionResult> GetAll([FromQuery] GetAllLeaveTypesQuery query, CancellationToken cancellationToken)
        {
            var response = await mediator.Send(query, cancellationToken);
            return Ok(response);
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult> GetById([FromRoute] int id)
        {
            var response = await mediator.Send(new GetLeaveTypeByIdQuery(id));

            if (!response.Success)
            {
                return NotFound(response);
            }

            return Ok(response);
        }

        [HttpPost]
        [Authorize(Roles = "HRManager,SystemAdmin")]
        public async Task<IActionResult> Create([FromBody] CreateLeaveTypeCommand command, CancellationToken cancellationToken)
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
        public async Task<IActionResult> Update([FromRoute] int id, [FromBody] UpdateLeaveTypeCommand command,CancellationToken cancellationToken)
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
            var response = await mediator.Send(new DeleteLeaveTypeCommand(id), cancellationToken);
            if (!response.Success)
            {
                return BadRequest(response);
            }

            return NoContent();
        }
    }
}
