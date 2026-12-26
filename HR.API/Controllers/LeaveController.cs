using HR.Application.Features.Leave.Commands.SubmitLeaveRequest;
using HR.Application.Features.Leave.Queries.GetDepartmentLeaveRequests;
using HR.Application.Features.Leaves.Commands.ApproveEmployeeLeave;
using HR.Application.Features.Leaves.Queries.GetAllLeaveRequests;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HR.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class LeaveController (
        IMediator mediator): ControllerBase
    {
        [HttpGet]
        [Authorize(Roles = "HRManager,SystemAdmin")]
        public async Task<IActionResult> GetAllLeaveRequests([FromQuery] GetAllLeaveRequestsQuery query, CancellationToken cancellationToken)
        {
            var response = await mediator.Send(query, cancellationToken);
            if (!response.Success)
            {
                return BadRequest(response);
            }

            return Ok(response);
        }

        [HttpGet("getDeptLeaves")]
        [Authorize(Roles = "DepartmentHead")]
        public async Task<IActionResult> GetDepartmentEmployeeLeaveRequests([FromQuery] GetDepartmentLeaveRequestsQuery query, CancellationToken cancellationToken)
        {
            var departmentHeadIdClaim = User.FindFirst("EmployeeId")?.Value;
            if (!int.TryParse(departmentHeadIdClaim, out var managerId))
            {
                return Unauthorized(new { Message = "Invalid Token: Department Manager ID not found." });
            }

            query.ManagerId = managerId;

            var response = await mediator.Send(query, cancellationToken);
            if (!response.Success)
            {
                return BadRequest(response);
            }

            return Ok(response);
        }

        [HttpPatch("approve/{leaveId}")]
        [Authorize(Roles = "DepartmentHead")]
        public async Task<IActionResult> ApproveLeaveRequest([FromRoute] int leaveId, CancellationToken cancellationToken)
        {
            var departmentHeadIdClaim = User.FindFirst("EmployeeId")?.Value;
            if (!int.TryParse(departmentHeadIdClaim, out var managerId))
            {
                return Unauthorized(new { Message = "Invalid Token: Deparment Manager With ID not found." });
            }
            
            var response = await mediator.Send(new ApproveEmployeeLeaveCommand(leaveId, managerId), cancellationToken);
            if (!response.Success)
            {
                return BadRequest(response);
            }
            return Ok(response);
        }


        [HttpPost("SubmitLeaveRequest")]
        [Authorize(Roles = "Employee")]
        public async Task<IActionResult> SubmitLeaveRequest([FromBody] SubmitLeaveRequestCommand command, CancellationToken cancellationToken)
        {
            var employeeIdClaim = User.FindFirst("EmployeeId")?.Value;
            if (!int.TryParse(employeeIdClaim, out var employeeId))
            {
                return Unauthorized(new { Message = "Invalid Token: Employee ID not found." });
            }

            command.EmployeeId = employeeId;

            var response = await mediator.Send(command, cancellationToken);
            if (!response.Success)
            {
                return BadRequest(response);
            }
            return Ok(response);
        }
    }
}
