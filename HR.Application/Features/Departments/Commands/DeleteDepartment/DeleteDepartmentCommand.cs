using HR.Application.Shared;
using MediatR;

namespace HR.Application.Features.Departments.Commands.DeleteDepartment
{
    public class DeleteDepartmentCommand(int id) : IRequest<ApiResponse<int>>
    {
        public int Id { get; } = id;
    }
}
