using HR.Application.Features.Employee.Commands.PromoteToDepartmentManager;
using HR.Application.Features.Employee.DTOs;
using HR.Application.Features.Employee.Queries.GetAllEmployees;
using HR.Application.Features.Employee.Queries.GetEmployeeById;
using HR.Application.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HR.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class EmployeeController (
        IMediator mediator) : ControllerBase
    {
        [HttpGet]
        [Authorize(Roles = "HRManager,SystemAdmin")]
        public async Task<ActionResult> GetAll([FromQuery] GetAllEmployeesQuery query, CancellationToken cancellationToken)
        {
            var response = await mediator.Send(query, cancellationToken);
            if(!response.Success)
            {
                return BadRequest(response);
            }

            return Ok(response);
        }
        [HttpGet("{id:int}")]
        [Authorize(Roles = "HRManager,SystemAdmin,Employee")]
        public async Task<ActionResult> GetById([FromRoute] int id)
        {
            var employee = await mediator.Send(new GetEmployeeByIdQuery(id));
            return Ok(ApiResponse<EmployeeReadDTO>.SuccessResponse(employee, "Employee retrieved successfully"));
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
