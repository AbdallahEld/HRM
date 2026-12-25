using HR.Application.Features.Employee.DTOs;
using HR.Application.Shared;
using MediatR;

namespace HR.Application.Features.Employee.Queries.GetEmployeeById
{
    public class GetEmployeeByIdQuery (int id) : IRequest<ApiResponse<EmployeeReadDTO>>
    {
        public int Id { get; } = id;
    }
}
