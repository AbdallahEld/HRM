using HR.Application.Features.Attendance.Commands.ClockIn;
using HR.Application.Features.Attendance.Services;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using System.Reflection.Metadata;

namespace HR.Tests.Features.Attendance
{
    using Employee = HR.Domain.Data.Entities.Employee;
    using Location = HR.Domain.Data.Entities.Location;
    using LocationShifts = HR.Domain.Data.Entities.LocationShifts;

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
            var clockServiceMock = new Mock<IClockService>();

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync((Employee)null);

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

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
            var clockServiceMock = new Mock<IClockService>();

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee { Id = request.EmployeeId, DefaultShiftId = 1 });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync((Location)null);

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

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
            var clockServiceMock = new Mock<IClockService>();

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee { Id = request.EmployeeId, DefaultShiftId = 1 });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync(new Location { Id = request.LocationId });

            unitOfWorkMock
                .Setup(uo => uo._LocationShiftsRepositroy.GetAsync(It.IsAny<Expression<Func<LocationShifts, bool>>>()))
                .ReturnsAsync((HR.Domain.Data.Entities.LocationShifts)null);

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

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
            var clockServiceMock = new Mock<IClockService>();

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
                clockServiceMock.Object);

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

        [Fact]
        public async Task Handle_WhenEmployeeTooFarFromWorkPlace_ShouldReturnFaiureResponse()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();

            var clockServiceMock = new Mock<IClockService>();

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee { Id = request.EmployeeId, DefaultShiftId = 1, CanWorkRemotely = false });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync(new Location { Id = request.LocationId, IsRemote = false, Lat = 30.0500M, Long = 31.2500M });

            unitOfWorkMock
                .Setup(uo => uo._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>()))
                .ReturnsAsync(new LocationShifts
                {
                    LocationId = request.LocationId,
                    ShiftId = 1
                });

            clockServiceMock
                .Setup(cs => cs.CalculateDistance(request.Lat, request.Long, It.IsAny<decimal>(), It.IsAny<decimal>()))
                .Returns(200);

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);

            Assert.Contains("You are too far from the workplace. Distance: 200m.", result.Errors);

            unitOfWorkMock.Verify
                (uo => uo._AttendanceRepository.AddAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                    Times.Never);

            unitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                    Times.Never);
        }

        [Fact]
        public async Task Handle_WhenEmployeeAlreadyClockedIn_ShouldReturnFailureResponse()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();

            var clockServiceMock = new Mock<IClockService>();

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee { Id = request.EmployeeId, DefaultShiftId = 1 });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync(new Location { Id = request.LocationId, IsRemote = false, Lat = 30.0441M, Long = 31.2356M });

            unitOfWorkMock
                .Setup(uo => uo._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>()))
                .ReturnsAsync(new LocationShifts
                {
                    LocationId = request.LocationId,
                    ShiftId = 1
                });

            unitOfWorkMock
                .Setup(uo => uo._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<HR.Domain.Data.Entities.Attendance, bool>>>()))
                .ReturnsAsync(new HR.Domain.Data.Entities.Attendance
                {
                    EmployeeId = request.EmployeeId,
                    LocationId = request.LocationId
                });

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);

            Assert.Contains("You have already clocked in today.", result.Errors);

            unitOfWorkMock.Verify
                (uo => uo._AttendanceRepository.AddAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                    Times.Never);

            unitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                    Times.Never);
        }

        [Fact]
        public async Task Handle_WhenClockInSuccessful_ShouldReturnSuccessResponse()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var clockServiceMock = new Mock<IClockService>();

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee { Id = request.EmployeeId, DefaultShiftId = 1 });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync(new Location { Id = request.LocationId, IsRemote = false, Lat = 30.0441M, Long = 31.2356M });

            unitOfWorkMock
                .Setup(uo => uo._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>()))
                .ReturnsAsync(new LocationShifts
                {
                    LocationId = request.LocationId,
                    ShiftId = 1
                });

            clockServiceMock
                .Setup(cs => cs.CalculateDistance(request.Lat, request.Long, It.IsAny<decimal>(), It.IsAny<decimal>()))
                .Returns(50);

            unitOfWorkMock
                .Setup(uo => uo._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<HR.Domain.Data.Entities.Attendance, bool>>>()))
                .ReturnsAsync((HR.Domain.Data.Entities.Attendance)null);

            unitOfWorkMock
                .Setup(uo => uo._ShiftRepository.GetByIdAsync(It.IsAny<int>()))
                .ReturnsAsync(new Shift { Id = 1, StartTime = TimeOnly.FromDateTime(DateTime.Now), EndTime = TimeOnly.FromDateTime(DateTime.Now.AddHours(8)) });

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);

            unitOfWorkMock.Verify
                (uo => uo._AttendanceRepository.AddAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(a =>
                    a.EmployeeId == request.EmployeeId &&
                    a.LocationId == request.LocationId &&
                    a.ShiftId == 1)),
                    Times.Once);

            unitOfWorkMock.Verify
                (uo => uo.SaveChangesAsync(),
                    Times.Once);

            clockServiceMock.Verify(
                cs => cs.CalculateDistance(request.Lat, request.Long, It.IsAny<decimal>(), It.IsAny<decimal>()),
                Times.Once);
        }

        [Fact]
        public async Task Handle_WhenEmployeeAllowedToWorkRemotely_ShouldReturnSuccessResponse()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var clockServiceMock = new Mock<IClockService>();

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee { Id = request.EmployeeId, DefaultShiftId = 1, CanWorkRemotely = true });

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

            unitOfWorkMock.Setup(uo => uo._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<HR.Domain.Data.Entities.Attendance, bool>>>()))
                .ReturnsAsync((HR.Domain.Data.Entities.Attendance)null);

            unitOfWorkMock
                .Setup(uo => uo._ShiftRepository.GetByIdAsync(It.IsAny<int>()))
                .ReturnsAsync(new Shift { Id = 1, StartTime = TimeOnly.FromDateTime(DateTime.Now), EndTime = TimeOnly.FromDateTime(DateTime.Now.AddHours(8)) });

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);

            unitOfWorkMock.Verify
                (uo => uo._AttendanceRepository.AddAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(a =>
                    a.EmployeeId == request.EmployeeId &&
                    a.LocationId == request.LocationId &&
                    a.ShiftId == 1)),
                    Times.Once);

            unitOfWorkMock.Verify
                (uo => uo.SaveChangesAsync(),
                    Times.Once);

            clockServiceMock.
                Verify(
                cs => cs.CalculateDistance(
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>()),
                Times.Never);
        }

        [Fact]
        public async Task Handle_WhenEmployeeClocksInBeforeShiftStarts_ShouldHaveZeroLateMinutes()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var clockServiceMock = new Mock<IClockService>();

            clockServiceMock
                .Setup(cs => cs.GetCurrentTimeInEgypt())
                .Returns(new DateTime(2026, 12, 12, 8, 50, 0));

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee
                {
                    Id = request.EmployeeId,
                    DefaultShiftId = 1
                });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync(new Location
                {
                    Id = request.LocationId,
                    IsRemote = false,
                    Lat = 30.0441M,
                    Long = 31.2356M
                });

            unitOfWorkMock
                .Setup(uo => uo._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>()))
                .ReturnsAsync(new LocationShifts
                {
                    LocationId = request.LocationId,
                    ShiftId = 1
                });

            clockServiceMock
                .Setup(cs => cs.CalculateDistance(
                    request.Lat,
                    request.Long,
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>()))
                .Returns(50);

            unitOfWorkMock
                .Setup(uo => uo._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<HR.Domain.Data.Entities.Attendance, bool>>>()))
                .ReturnsAsync((HR.Domain.Data.Entities.Attendance)null);

            unitOfWorkMock
                .Setup(uo => uo._ShiftRepository.GetByIdAsync(It.IsAny<int>()))
                .ReturnsAsync(new Shift
                {
                    Id = 1,
                    IsFlexible = false,
                    StartTime = TimeOnly.FromDateTime(new DateTime(2026, 12, 12, 9, 0, 0)),
                    GracePeriodMinutes = 15
                });

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);

            unitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.AddAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(a =>
                    a.LateMinutes == 0 &&
                    a.TimeIn == new TimeOnly(8, 50))),
                Times.Once);

            unitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once);
        }

        [Fact]
        public async Task Handle_WhenClockInExactlyAtShiftTime_ShouldHaveZeroLateMinutes()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var clockServiceMock = new Mock<IClockService>();

            clockServiceMock
                .Setup(cs => cs.GetCurrentTimeInEgypt())
                .Returns(new DateTime(2026, 12, 12, 9, 0, 0));

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee
                {
                    Id = request.EmployeeId,
                    DefaultShiftId = 1
                });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync(new Location
                {
                    Id = request.LocationId,
                    IsRemote = false,
                    Lat = 30.0441M,
                    Long = 31.2356M
                });

            unitOfWorkMock
                .Setup(uo => uo._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>()))
                .ReturnsAsync(new LocationShifts
                {
                    LocationId = request.LocationId,
                    ShiftId = 1
                });

            clockServiceMock
                .Setup(cs => cs.CalculateDistance(
                    request.Lat,
                    request.Long,
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>()))
                .Returns(50);

            unitOfWorkMock
                .Setup(uo => uo._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<HR.Domain.Data.Entities.Attendance, bool>>>()))
                .ReturnsAsync((HR.Domain.Data.Entities.Attendance)null);

            unitOfWorkMock
                .Setup(uo => uo._ShiftRepository.GetByIdAsync(It.IsAny<int>()))
                .ReturnsAsync(new Shift
                {
                    Id = 1,
                    IsFlexible = false,
                    StartTime = TimeOnly.FromDateTime(new DateTime(2026, 12, 12, 9, 0, 0)),
                    GracePeriodMinutes = 15
                });

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);

            unitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.AddAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(a =>
                    a.LateMinutes == 0 &&
                    a.TimeIn == new TimeOnly(9, 00))),
                Times.Once);

            unitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once);
        }

        [Fact]
        public async Task Handle_WhenClockInWithInGracePeriod_ShouldHaveZeroLateMinutes()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var clockServiceMock = new Mock<IClockService>();

            clockServiceMock
                .Setup(cs => cs.GetCurrentTimeInEgypt())
                .Returns(new DateTime(2026, 12, 12, 9, 10, 0));

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee
                {
                    Id = request.EmployeeId,
                    DefaultShiftId = 1
                });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync(new Location
                {
                    Id = request.LocationId,
                    IsRemote = false,
                    Lat = 30.0441M,
                    Long = 31.2356M
                });

            unitOfWorkMock
                .Setup(uo => uo._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>()))
                .ReturnsAsync(new LocationShifts
                {
                    LocationId = request.LocationId,
                    ShiftId = 1
                });

            clockServiceMock
                .Setup(cs => cs.CalculateDistance(
                    request.Lat,
                    request.Long,
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>()))
                .Returns(50);

            unitOfWorkMock
                .Setup(uo => uo._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<HR.Domain.Data.Entities.Attendance, bool>>>()))
                .ReturnsAsync((HR.Domain.Data.Entities.Attendance)null);

            unitOfWorkMock
                .Setup(uo => uo._ShiftRepository.GetByIdAsync(It.IsAny<int>()))
                .ReturnsAsync(new Shift
                {
                    Id = 1,
                    IsFlexible = false,
                    StartTime = TimeOnly.FromDateTime(new DateTime(2026, 12, 12, 9, 0, 0)),
                    GracePeriodMinutes = 15
                });

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);

            unitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.AddAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(a =>
                    a.LateMinutes == 0 &&
                    a.TimeIn == new TimeOnly(9, 10))),
                Times.Once);

            unitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once);
        }

        [Fact]
        public async Task Handle_WhenClockInAfterGracePeriod_ShouldHaveLateMinutes()
        {
            var request = new ClockInCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };

            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var clockServiceMock = new Mock<IClockService>();

            clockServiceMock
                .Setup(cs => cs.GetCurrentTimeInEgypt())
                .Returns(new DateTime(2026, 12, 12, 9, 20, 0));

            unitOfWorkMock
                .Setup(uo => uo._EmployeeRepository.GetByIdAsync(request.EmployeeId))
                .ReturnsAsync(new Employee
                {
                    Id = request.EmployeeId,
                    DefaultShiftId = 1
                });

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(request.LocationId))
                .ReturnsAsync(new Location
                {
                    Id = request.LocationId,
                    IsRemote = false,
                    Lat = 30.0441M,
                    Long = 31.2356M
                });

            unitOfWorkMock
                .Setup(uo => uo._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>()))
                .ReturnsAsync(new LocationShifts
                {
                    LocationId = request.LocationId,
                    ShiftId = 1
                });

            clockServiceMock
                .Setup(cs => cs.CalculateDistance(
                    request.Lat,
                    request.Long,
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>()))
                .Returns(50);

            unitOfWorkMock
                .Setup(uo => uo._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<HR.Domain.Data.Entities.Attendance, bool>>>()))
                .ReturnsAsync((HR.Domain.Data.Entities.Attendance)null);

            unitOfWorkMock
                .Setup(uo => uo._ShiftRepository.GetByIdAsync(It.IsAny<int>()))
                .ReturnsAsync(new Shift
                {
                    Id = 1,
                    IsFlexible = false,
                    StartTime = TimeOnly.FromDateTime(new DateTime(2026, 12, 12, 9, 0, 0)),
                    GracePeriodMinutes = 15
                });

            var handler = new ClockInCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);

            unitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.AddAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(a =>
                    a.LateMinutes == 20 &&
                    a.TimeIn == new TimeOnly(9, 20))),
                Times.Once);

            unitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once);
        }
    }
}
