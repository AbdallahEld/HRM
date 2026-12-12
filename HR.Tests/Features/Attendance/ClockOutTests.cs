using HR.Application.Features.Attendance.Commands.ClockOut;
using HR.Application.Features.Attendance.Services;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;

namespace HR.Tests.Features.Attendance
{
    public class ClockOutTests
    {
        private (
            ClockOutCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock,
            Mock<IClockService> ClockServiceMock
        ) CreateScenario(
            DateTime fixedTime,
            HR.Domain.Data.Entities.Attendance? attendance,
            Location? location,
            Shift? shift,
            double distance = 50)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var clockServiceMock = new Mock<IClockService>();

            clockServiceMock
                .Setup(cs => cs.GetCurrentTimeInEgypt())
                .Returns(fixedTime);

            clockServiceMock
                .Setup(cs => cs.CalculateDistance(
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>()))
                .Returns(distance);

            unitOfWorkMock
                .Setup(uo => uo._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<HR.Domain.Data.Entities.Attendance, bool>>>()))
                .ReturnsAsync(attendance!);

            unitOfWorkMock
                .Setup(uo => uo._LocationRepository.GetByIdAsync(1))
                .ReturnsAsync(location!);

            unitOfWorkMock
                .Setup(uo => uo._ShiftRepository.GetByIdAsync(1))
                .ReturnsAsync(shift!);

            var handler = new ClockOutCommandHandler(
                unitOfWorkMock.Object,
                clockServiceMock.Object);

            return (handler, unitOfWorkMock, clockServiceMock);
        }

        private static ClockOutCommand CreateRequest()
        {
            return new ClockOutCommand
            {
                EmployeeId = 1,
                LocationId = 1,
                Lat = 30.0444M,
                Long = 31.2357M
            };
        }

        private static HR.Domain.Data.Entities.Attendance CreateAttendance(DateTime fixedTime)
        {
            return new HR.Domain.Data.Entities.Attendance
            {
                Id = 1,
                EmployeeId = 1,
                Date = DateOnly.FromDateTime(fixedTime),
                TimeIn = new TimeOnly(9, 0),
                ShiftId = 1
            };
        }

        private static Location CreateLocation(bool isRemote = false)
        {
            return new Location
            {
                Id = 1,
                Address = isRemote ? "Remote Office" : "Office",
                Lat = 30.0445M,
                Long = 31.2350M,
                IsRemote = isRemote
            };
        }

        private static Shift CreateFixedShift(int gracePeriodMinutes = 30)
        {
            return new Shift
            {
                Id = 1,
                Name = "Standard Shift",
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(17, 0),
                IsFlexible = false,
                RequiredHours = 8,
                GracePeriodMinutes = gracePeriodMinutes
            };
        }

        private static Shift CreateFlexibleShift(int gracePeriodMinutes = 30)
        {
            return new Shift
            {
                Id = 1,
                Name = "Flexible Shift",
                IsFlexible = true,
                RequiredHours = 8,
                GracePeriodMinutes = gracePeriodMinutes
            };
        }

        [Fact]
        public async Task Handle_WhenNoActiveClockInRecord_ShouldReturnFailureResponse()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);

            var scenario = CreateScenario(
                fixedTime,
                null,
                CreateLocation(),
                CreateFixedShift());

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.False(result.Success);

            Assert.Contains(
                "No active clock-in record found for today to clock out from.",
                result.Errors);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenLocationNotFound_ShouldReturnFailureResponse()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);

            var scenario = CreateScenario(
                fixedTime,
                CreateAttendance(fixedTime),
                null,
                CreateFixedShift());

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("Location not found.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenEmployeeTooFarFromWorkPlace_ShouldReturnFailureResponse()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);

            var scenario = CreateScenario(
                fixedTime,
                CreateAttendance(fixedTime),
                CreateLocation(),
                CreateFixedShift(),
                distance: 3000);

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.False(result.Success);

            Assert.Contains(
                "You are too far from the workplace. Distance: 3000m.",
                result.Errors);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenShiftDataNotFound_ShouldReturnFailureResponse()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);

            var scenario = CreateScenario(
                fixedTime,
                CreateAttendance(fixedTime),
                CreateLocation(),
                null,
                distance: 50);

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("Shift data not found.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenLocationIsRemote_ShouldSkipDistanceValidation()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);

            var scenario = CreateScenario(
                fixedTime,
                CreateAttendance(fixedTime),
                CreateLocation(isRemote: true),
                CreateFixedShift());

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);

            scenario.ClockServiceMock.Verify(
                cs => cs.CalculateDistance(
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenEmployeeWithinAllowedDistance_ShouldContinueClockOut()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);

            var scenario = CreateScenario(
                fixedTime,
                CreateAttendance(fixedTime),
                CreateLocation(),
                CreateFixedShift(),
                distance: 100);

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);

            scenario.ClockServiceMock.Verify(
                cs => cs.CalculateDistance(
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenClockOutBeforeShiftEnds_CalculateEarlyDepartureMinutes()
        {
            var fixedTime = new DateTime(2026, 12, 12, 13, 0, 0);
            var attendance = CreateAttendance(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(),
                CreateFixedShift());

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);

            Assert.Equal(new TimeOnly(13, 0), attendance.TimeOut);
            Assert.Equal(240, attendance.EarlyDepartureMinutes);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(
                        a => a.EarlyDepartureMinutes == 240)),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());

            scenario.ClockServiceMock.Verify(
                cs => cs.CalculateDistance(
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenClockOutExactlyAtShiftEnd_EarlyDepartureShouldBeZero()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);
            var attendance = CreateAttendance(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(),
                CreateFixedShift());

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);

            Assert.Equal(new TimeOnly(17, 0), attendance.TimeOut);
            Assert.Equal(0, attendance.EarlyDepartureMinutes);
            Assert.Equal(0, attendance.OverTimeHours);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(
                        a => a.EarlyDepartureMinutes == 0 &&
                             a.OverTimeHours == 0)),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenClockOutWithinOverTimeGracePeriod_ShouldHaveNoOverTime()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 30, 0);
            var attendance = CreateAttendance(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(),
                CreateFixedShift(gracePeriodMinutes: 60));

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);

            Assert.Equal(0, attendance.OverTimeHours);
            Assert.Equal(0, attendance.EarlyDepartureMinutes);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(
                        a => a.EarlyDepartureMinutes == 0 &&
                             a.OverTimeHours == 0)),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenClockOutAfterOverTimeGracePeriod_ShouldHaveOverTime()
        {
            var fixedTime = new DateTime(2026, 12, 12, 18, 0, 0);
            var attendance = CreateAttendance(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(),
                CreateFixedShift(gracePeriodMinutes: 30));

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);

            Assert.Equal(1, attendance.OverTimeHours);
            Assert.Equal(0, attendance.EarlyDepartureMinutes);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(
                        a => a.EarlyDepartureMinutes == 0 &&
                             a.OverTimeHours == 1)),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenFlexibleShiftAndWorkedHoursLessThanRequired_ShouldCalculateEarlyDepartureMinutes()
        {
            var fixedTime = new DateTime(2026, 12, 12, 16, 0, 0);
            var attendance = CreateAttendance(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(isRemote: true),
                CreateFlexibleShift());

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);

            Assert.Equal(new TimeOnly(16, 0), attendance.TimeOut);
            Assert.Equal(60, attendance.EarlyDepartureMinutes);
            Assert.Equal(0, attendance.OverTimeHours);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(
                        a => a.EarlyDepartureMinutes == 60 &&
                             a.OverTimeHours == 0)),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());

            scenario.ClockServiceMock.Verify(
                cs => cs.CalculateDistance(
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenFlexibleShiftAndWorkedHoursExactlyEqualRequired_ShouldHaveNoEarlyDepartureOrOverTime()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);
            var attendance = CreateAttendance(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(isRemote: true),
                CreateFlexibleShift());

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);

            Assert.Equal(new TimeOnly(17, 0), attendance.TimeOut);
            Assert.Equal(0, attendance.EarlyDepartureMinutes);
            Assert.Equal(0, attendance.OverTimeHours);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(
                        a => a.EarlyDepartureMinutes == 0 &&
                             a.OverTimeHours == 0)),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenFlexibleShiftAndExtraTimeWithinGracePeriod_ShouldHaveNoOverTime()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 30, 0);
            var attendance = CreateAttendance(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(isRemote: true),
                CreateFlexibleShift(gracePeriodMinutes: 60));

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);

            Assert.Equal(0, attendance.EarlyDepartureMinutes);
            Assert.Equal(0, attendance.OverTimeHours);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(
                        a => a.EarlyDepartureMinutes == 0 &&
                             a.OverTimeHours == 0)),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenFlexibleShiftAndExtraTimeExceedsGracePeriod_ShouldCalculateOverTimeHours()
        {
            var fixedTime = new DateTime(2026, 12, 12, 18, 30, 0);
            var attendance = CreateAttendance(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(isRemote: true),
                CreateFlexibleShift(gracePeriodMinutes: 30));

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);

            Assert.Equal(0, attendance.EarlyDepartureMinutes);
            Assert.Equal(1, attendance.OverTimeHours);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.Is<HR.Domain.Data.Entities.Attendance>(
                        a => a.EarlyDepartureMinutes == 0 &&
                             a.OverTimeHours == 1)),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }
    }
}
