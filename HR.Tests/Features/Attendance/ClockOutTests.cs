using HR.Application.Features.Attendance.Commands.ClockOut;
using HR.Application.Features.Attendance.Services;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;

namespace HR.Tests.Features.Attendance
{
    using Location = HR.Domain.Data.Entities.Location;
    using LocationShifts = HR.Domain.Data.Entities.LocationShifts;

    public class ClockOutTests
    {
        private const int AttendanceId = 10;
        private const int EmployeeId = 20;
        private const int LocationId = 30;
        private const int ShiftId = 40;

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
                .Setup(uo => uo._LocationRepository.GetByIdAsync(LocationId))
                .ReturnsAsync(location!);

            unitOfWorkMock
                .Setup(uo => uo._ShiftRepository.GetByIdAsync(ShiftId))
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
                EmployeeId = EmployeeId,
                LocationId = LocationId,
                Lat = 30.0444M,
                Long = 31.2357M
            };
        }

        private static HR.Domain.Data.Entities.Attendance CreateAttendance(
            DateTime fixedTime,
            TimeOnly? timeIn = null)
        {
            return new HR.Domain.Data.Entities.Attendance
            {
                Id = AttendanceId,
                EmployeeId = EmployeeId,
                Date = DateOnly.FromDateTime(fixedTime),
                TimeIn = timeIn,
                ShiftId = ShiftId
            };
        }

        private static HR.Domain.Data.Entities.Attendance CreateAttendanceWithDefaultTimeIn(DateTime fixedTime)
            => CreateAttendance(fixedTime, new TimeOnly(9, 0));

        private static Location CreateLocation(bool isRemote = false)
        {
            return new Location
            {
                Id = LocationId,
                Address = isRemote ? "Remote Office" : "Office",
                Lat = 30.0445M,
                Long = 31.2350M,
                IsRemote = isRemote
            };
        }

        private static Shift CreateFixedShift(
            int gracePeriodMinutes = 30,
            TimeOnly? endTime = null)
        {
            return new Shift
            {
                Id = ShiftId,
                Name = "Standard Shift",
                StartTime = new TimeOnly(9, 0),
                EndTime = endTime,
                IsFlexible = false,
                RequiredHours = 8,
                GracePeriodMinutes = gracePeriodMinutes
            };
        }

        private static Shift CreateDefaultFixedShift(int gracePeriodMinutes = 30)
            => CreateFixedShift(gracePeriodMinutes, new TimeOnly(17, 0));

        private static Shift CreateFlexibleShift(int gracePeriodMinutes = 30)
        {
            return new Shift
            {
                Id = ShiftId,
                Name = "Flexible Shift",
                IsFlexible = true,
                RequiredHours = 8,
                GracePeriodMinutes = gracePeriodMinutes
            };
        }

        [Fact]
        public async Task Handle_ShouldQueryActiveAttendanceForEmployeeAndTodayWithoutTimeOut()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);
            var today = DateOnly.FromDateTime(fixedTime);
            Expression<Func<HR.Domain.Data.Entities.Attendance, bool>>? capturedPredicate = null;

            var scenario = CreateScenario(
                fixedTime,
                CreateAttendanceWithDefaultTimeIn(fixedTime),
                CreateLocation(),
                CreateDefaultFixedShift());

            scenario.UnitOfWorkMock
                .Setup(uo => uo._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<HR.Domain.Data.Entities.Attendance, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<HR.Domain.Data.Entities.Attendance, object>>[]>()))
                .Callback<
                    Expression<Func<HR.Domain.Data.Entities.Attendance, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<HR.Domain.Data.Entities.Attendance, object>>[]>((expr, _, _, _) => capturedPredicate = expr)
                .ReturnsAsync(CreateAttendanceWithDefaultTimeIn(fixedTime));

            await scenario.Handler.Handle(CreateRequest(), CancellationToken.None);

            Assert.NotNull(capturedPredicate);
            var predicate = capturedPredicate!.Compile();

            Assert.True(predicate(new HR.Domain.Data.Entities.Attendance
            {
                EmployeeId = EmployeeId,
                Date = today,
                TimeOut = null
            }));

            Assert.False(predicate(new HR.Domain.Data.Entities.Attendance
            {
                EmployeeId = EmployeeId + 1,
                Date = today,
                TimeOut = null
            }));

            Assert.False(predicate(new HR.Domain.Data.Entities.Attendance
            {
                EmployeeId = EmployeeId,
                Date = today.AddDays(-1),
                TimeOut = null
            }));

            Assert.False(predicate(new HR.Domain.Data.Entities.Attendance
            {
                EmployeeId = EmployeeId,
                Date = today,
                TimeOut = new TimeOnly(16, 0)
            }));
        }

        [Fact]
        public async Task Handle_WhenNoActiveClockInRecord_ShouldReturnFailureResponse()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);

            var scenario = CreateScenario(
                fixedTime,
                null,
                CreateLocation(),
                CreateDefaultFixedShift());

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Clock-Out failed", result.Message);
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
                CreateAttendanceWithDefaultTimeIn(fixedTime),
                null,
                CreateDefaultFixedShift());

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Clock-Out failed", result.Message);
            Assert.Contains("Location not found.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(
                    It.IsAny<HR.Domain.Data.Entities.Attendance>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Never());
        }

        [Theory]
        [InlineData(100.1, 100)]
        [InlineData(150.6, 151)]
        [InlineData(3000, 3000)]
        public async Task Handle_WhenEmployeeTooFarFromWorkPlace_ShouldReturnFailureResponse(
            double distance,
            int expectedRoundedDistance)
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);
            var request = CreateRequest();
            var location = CreateLocation();

            var scenario = CreateScenario(
                fixedTime,
                CreateAttendanceWithDefaultTimeIn(fixedTime),
                location,
                CreateDefaultFixedShift(),
                distance: distance);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Clock-Out failed", result.Message);
            Assert.Contains(
                $"You are too far from the workplace. Distance: {expectedRoundedDistance}m.",
                result.Errors);

            scenario.ClockServiceMock.Verify(
                cs => cs.CalculateDistance(request.Lat, request.Long, location.Lat, location.Long),
                Times.Once());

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
                CreateAttendanceWithDefaultTimeIn(fixedTime),
                CreateLocation(),
                null,
                distance: 50);

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Clock-Out failed", result.Message);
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
            var attendance = CreateAttendanceWithDefaultTimeIn(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(isRemote: true),
                CreateDefaultFixedShift());

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(AttendanceId, result.Data);
            Assert.Equal("Clocked-Out successfully", result.Message);
            Assert.Equal(new TimeOnly(17, 0), attendance.TimeOut);

            scenario.ClockServiceMock.Verify(
                cs => cs.CalculateDistance(
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>(),
                    It.IsAny<decimal>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(attendance),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenEmployeeAtMaxAllowedDistance_ShouldContinueClockOut()
        {
            var fixedTime = new DateTime(2026, 12, 12, 17, 0, 0);
            var request = CreateRequest();
            var location = CreateLocation();
            var attendance = CreateAttendanceWithDefaultTimeIn(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                location,
                CreateDefaultFixedShift(),
                distance: 100);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(AttendanceId, result.Data);
            Assert.Equal("Clocked-Out successfully", result.Message);
            Assert.Equal(new TimeOnly(17, 0), attendance.TimeOut);

            scenario.ClockServiceMock.Verify(
                cs => cs.CalculateDistance(request.Lat, request.Long, location.Lat, location.Long),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(attendance),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Theory]
        [InlineData(13, 0, 30, 240, 0)]
        [InlineData(17, 0, 30, 0, 0)]
        [InlineData(17, 30, 60, 0, 0)]
        [InlineData(17, 30, 30, 0, 0)]
        [InlineData(18, 0, 30, 0, 1)]
        [InlineData(18, 30, 30, 0, 1)]
        public async Task Handle_WhenFixedShift_ShouldCalculateEarlyDepartureAndOverTime(
            int clockOutHour,
            int clockOutMinute,
            int gracePeriodMinutes,
            int expectedEarlyDepartureMinutes,
            int expectedOverTimeHours)
        {
            var fixedTime = new DateTime(2026, 12, 12, clockOutHour, clockOutMinute, 0);
            var attendance = CreateAttendanceWithDefaultTimeIn(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(),
                CreateDefaultFixedShift(gracePeriodMinutes));

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(AttendanceId, result.Data);
            Assert.Equal("Clocked-Out successfully", result.Message);
            Assert.Equal(new TimeOnly(clockOutHour, clockOutMinute), attendance.TimeOut);
            Assert.Equal(expectedEarlyDepartureMinutes, attendance.EarlyDepartureMinutes);
            Assert.Equal(expectedOverTimeHours, attendance.OverTimeHours);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(attendance),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenFixedShiftAndEndTimeIsNull_ShouldClockOutWithoutEarlyDepartureOrOverTime()
        {
            var fixedTime = new DateTime(2026, 12, 12, 15, 0, 0);
            var attendance = CreateAttendanceWithDefaultTimeIn(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(),
                CreateFixedShift(endTime: null));

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(AttendanceId, result.Data);
            Assert.Equal("Clocked-Out successfully", result.Message);
            Assert.Equal(new TimeOnly(15, 0), attendance.TimeOut);
            Assert.Equal(0, attendance.EarlyDepartureMinutes);
            Assert.Equal(0, attendance.OverTimeHours);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(attendance),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Theory]
        [InlineData(16, 0, 30, 60, 0)]
        [InlineData(17, 0, 30, 0, 0)]
        [InlineData(17, 30, 60, 0, 0)]
        [InlineData(17, 30, 30, 0, 0)]
        [InlineData(18, 30, 30, 0, 1)]
        public async Task Handle_WhenFlexibleShift_ShouldCalculateEarlyDepartureAndOverTime(
            int clockOutHour,
            int clockOutMinute,
            int gracePeriodMinutes,
            int expectedEarlyDepartureMinutes,
            int expectedOverTimeHours)
        {
            var fixedTime = new DateTime(2026, 12, 12, clockOutHour, clockOutMinute, 0);
            var attendance = CreateAttendanceWithDefaultTimeIn(fixedTime);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(isRemote: true),
                CreateFlexibleShift(gracePeriodMinutes));

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(AttendanceId, result.Data);
            Assert.Equal("Clocked-Out successfully", result.Message);
            Assert.Equal(new TimeOnly(clockOutHour, clockOutMinute), attendance.TimeOut);
            Assert.Equal(expectedEarlyDepartureMinutes, attendance.EarlyDepartureMinutes);
            Assert.Equal(expectedOverTimeHours, attendance.OverTimeHours);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(attendance),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenFlexibleShiftAndTimeInIsNull_ShouldClockOutWithoutEarlyDepartureOrOverTime()
        {
            var fixedTime = new DateTime(2026, 12, 12, 16, 0, 0);
            var attendance = CreateAttendance(fixedTime, timeIn: null);

            var scenario = CreateScenario(
                fixedTime,
                attendance,
                CreateLocation(isRemote: true),
                CreateFlexibleShift());

            var result = await scenario.Handler.Handle(
                CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(AttendanceId, result.Data);
            Assert.Equal("Clocked-Out successfully", result.Message);
            Assert.Equal(new TimeOnly(16, 0), attendance.TimeOut);
            Assert.Equal(0, attendance.EarlyDepartureMinutes);
            Assert.Equal(0, attendance.OverTimeHours);

            scenario.UnitOfWorkMock.Verify(
                uo => uo._AttendanceRepository.UpdateAsync(attendance),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                uo => uo.SaveChangesAsync(),
                Times.Once());
        }
    }
}
