using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.LocationShifts.DTOs;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using MediatR;

namespace HR.Application.Features.LocationShifts.Commands.AssignShiftToLocation
{
    public class AssignShiftToLocationCommandHandler (
        IUnitOfWork unitOfWork) : IRequestHandler<AssignShiftToLocationCommand, ApiResponse<ShiftLocationDTO>>
    {
        public async Task<ApiResponse<ShiftLocationDTO>> Handle(AssignShiftToLocationCommand request, CancellationToken cancellationToken)
        {
            var shift = await unitOfWork._ShiftRepository.GetAsync(
                s => s.Id == request.ShiftId,
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (shift == null)
            {
                throw new NotFoundException(nameof(Domain.Data.Entities.Shift), request.ShiftId);
            }

            var location = await unitOfWork._LocationRepository.GetAsync(
                l => l.Id == request.LocationId,
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (location == null)
            {
                throw new NotFoundException(nameof(Domain.Data.Entities.Location), request.LocationId);
            }

            var existingAssignment = await unitOfWork._LocationShiftsRepositroy.GetAsync(
                ls => ls.ShiftId == request.ShiftId && ls.LocationId == request.LocationId,
                trackChanges: false,
                cancellationToken: cancellationToken);

            if (existingAssignment != null)
            {
                return ApiResponse<ShiftLocationDTO>.FailureResponse(
                    new List<string> { "Shift is already assigned to this location." },
                    "Assignment failed");
            }

            var locationShift = new Domain.Data.Entities.LocationShifts
            {
                ShiftId = request.ShiftId,
                LocationId = request.LocationId
            };

            await unitOfWork._LocationShiftsRepositroy.AddAsync(locationShift);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            var shiftLocationDTO = new ShiftLocationDTO
            {
                Shift = new Shift.DTOs.ShiftReadDTO
                {
                    Id = shift.Id,
                    Name = shift.Name,
                    IsFlexible = shift.IsFlexible,
                    RequiredHours = shift.RequiredHours,
                    StartTime = shift.StartTime,
                    EndTime = shift.EndTime,
                    GracePeriodMinutes = shift.GracePeriodMinutes
                },
                Location = new Location.DTOs.LocationReadDTO
                {
                    Id = location.Id,
                    IsRemote = location.IsRemote,
                    Address = location.Address,
                    Lat = location.Lat,
                    Long = location.Long
                }
            };

            return ApiResponse<ShiftLocationDTO>.SuccessResponse(shiftLocationDTO, "Shift assigned to location successfully");
        }
    }
}
