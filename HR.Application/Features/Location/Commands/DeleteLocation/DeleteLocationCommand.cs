using HR.Application.Shared;
using MediatR;

namespace HR.Application.Features.Location.Commands.DeleteLocation
{
    public class DeleteLocationCommand(int id) : IRequest<ApiResponse<int>>
    {
        public int Id { get; } = id;
    }
}
