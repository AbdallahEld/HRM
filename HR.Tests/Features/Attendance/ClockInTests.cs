using HR.Application.Features.Attendance.Commands.ClockIn;
using HR.Application.Features.Attendance.Services;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;

namespace HR.Tests.Features.Attendance
{
    public class ClockInTests
    {
        [Fact]
        public async Task Handle_WhenEmployeeNotFound_ShouldReturnFailureResponse()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync((Employee)null);

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                null);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);

            Assert.Contains(
                "Employee or assigned shift not found.",
                result.Errors
                );

            unitOfWorkMock.Verify
                (uo => uo._AttendanceRepository.AddAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                    Times.Never);

            unitOfWorkMock.Verify
                (uo => uo.SaveChangesAsync(),
                    Times.Never);

        }

        [Fact]
        public async Task Handle_WhenLocationNotFound_ShouldReturnFailureResponse()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee { Id = request.EmployeeId });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync((Location)null);

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                null);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("Location not found.", result.Errors);

            unitOfWorkMock.Verify
                (uo => uo._AttendanceRepository.AddAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                    Times.Never);

            unitOfWorkMock.Verify
                (uo => uo.SaveChangesAsync(),
                    Times.Never);
        }

        [Fact]
        public async Task Handle_WhenShiftUnavailableAtLocation_ShouldReturnFailureResponse()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee { Id = request.EmployeeId, DefaultShiftId = 1 });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync(new Location { Id = request.LocationId });

            unitOfWorkMock
                .Setup(uo => uo._LocationShiftsRepositroy.GetAsync(ls => ls.LocationId == request.LocationId && ls.ShiftId == 1))
                .ReturnsAsync((HR.Domain.Data.Entities.LocationShifts)null);

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                null);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);

            Assert.Contains("Your assigned shift is not available at this location.", result.Errors);

            unitOfWorkMock.Verify
                (uo => uo._AttendanceRepository.AddAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                    Times.Never);

            unitOfWorkMock.Verify
                (uo => uo.SaveChangesAsync(),
                    Times.Never);
        }

        [Fact]
        public async Task Handle_WhenEmployeeNotAllowedToWorkRemotely_ShouldReturnFailureResponse()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee { Id = request.EmployeeId, DefaultShiftId = 1, CanWorkRemotely = false });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync(new Location { Id = request.LocationId, IsRemote = true });

            unitOfWorkMock
                .Setup(uo => uo._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>()))
                .ReturnsAsync(new LocationShifts
                {
                    LocationId = request.LocationId,
                    ShiftId = 1
                });

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                null);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);

            Assert.Contains("You do not have permission to work remotely.", result.Errors);

            unitOfWorkMock.Verify
                (uo => uo._AttendanceRepository.AddAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                    Times.Never);

            unitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                    Times.Never);
        }
    }
}
