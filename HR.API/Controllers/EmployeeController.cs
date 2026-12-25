using HR.Application.Common.Constants;
using HR.Application.Features.Employee.Commands.PromoteToDepartmentManager;
using HR.Application.Features.Employee.Queries.GetAllEmployees;
using HR.Application.Features.Employee.Queries.GetEmployeeById;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HR.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class EmployeeController(
        IMediator mediator) : ControllerBase
    {
        [HttpGet]
        [Authorize(Roles = "HRManager,SystemAdmin")]
        public async Task<ActionResult> GetAll([FromQuery] GetAllEmployeesQuery query, CancellationToken cancellationToken)
        {
            var response = await mediator.Send(query, cancellationToken);
            if (!response.Success)
            {
                return BadRequest(response);
            }

            return Ok(response);
        }
        [HttpGet("{id:int}")]
        [Authorize(Roles = "HRManager,SystemAdmin,Employee")]
        public async Task<ActionResult> GetById([FromRoute] int id, CancellationToken cancellationToken)
        {
            var isPrivileged = User.IsInRole(SystemRoles.HRManager) || User.IsInRole(SystemRoles.SystemAdmin);
            if (!isPrivileged)
            {
                var employeeIdClaim = User.FindFirst("EmployeeId")?.Value;
                if (!int.TryParse(employeeIdClaim, out var empId))
                {
                    return Unauthorized(new { Message = "Invalid Token: Employee ID not found." });
                }

                if (empId != id)
                {
                    return Forbid();
                }
            }

            var response = await mediator.Send(new GetEmployeeByIdQuery(id), cancellationToken);
            if (!response.Success)
            {
                return BadRequest(response);
            }

            return Ok(response);
        }

        [HttpPost("promote/{id:int}")]
        [Authorize(Roles = "HRManager,SystemAdmin")]
        public async Task<ActionResult> PromoteToDepartmentManager([FromRoute] int id, CancellationToken cancellationToken)
        {
            var command = new PromoteToDepartmentManagerCommand { EmployeeId = id };
            var result = await mediator.Send(command, cancellationToken);
            if (result.Success)
                return Ok(result);

            return BadRequest(result);
        }
    }
}
