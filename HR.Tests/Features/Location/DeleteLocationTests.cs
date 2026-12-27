using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Location.Commands.DeleteLocation;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using AttendanceEntity = HR.Domain.Data.Entities.Attendance;
using LocationEntity = HR.Domain.Data.Entities.Location;

namespace HR.Tests.Features.Location
{
    using LocationShifts = HR.Domain.Data.Entities.LocationShifts;

    public class DeleteLocationTests
    {
        private const int LocationId = 5;

        private static (
            DeleteLocationCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(
            LocationEntity? existingLocation,
            AttendanceEntity? existingAttendance = null,
            LocationShifts? existingLocationShift = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._LocationRepository.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(existingLocation);

            unitOfWorkMock
                .Setup(u => u._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<AttendanceEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<AttendanceEntity, object>>[]>()))
                .ReturnsAsync(existingAttendance);

            unitOfWorkMock
                .Setup(u => u._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationShifts, object>>[]>()))
                .ReturnsAsync(existingLocationShift);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            var handler = new DeleteLocationCommandHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static LocationEntity CreateLocation(int id = LocationId)
        {
            return new LocationEntity
            {
                Id = id,
                IsRemote = false,
                Address = "123 Main Street, Cairo",
                Lat = 30.0444m,
                Long = 31.2357m
            };
        }

        #region Command Tests

        [Fact]
        public void Constructor_ShouldInitializeIdProperty()
        {
            var command = new DeleteLocationCommand(LocationId);

            Assert.Equal(LocationId, command.Id);
        }

        #endregion

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenLocationNotFound_ShouldThrowNotFoundExceptionAndNotDelete()
        {
            var scenario = CreateHandlerScenario(existingLocation: null);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(new DeleteLocationCommand(999), CancellationToken.None));

            Assert.Equal("Location with Id = 999 was not found.", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<AttendanceEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<AttendanceEntity, object>>[]>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationShifts, object>>[]>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.DeleteAsync(It.IsAny<LocationEntity>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenReferencedByExistingAttendances_ShouldReturnFailureAndNotDelete()
        {
            Expression<Func<AttendanceEntity, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var existing = CreateLocation(id: LocationId);
            var existingAttendance = new AttendanceEntity { Id = 10, LocationId = LocationId };
            var scenario = CreateHandlerScenario(
                existingLocation: existing,
                existingAttendance: existingAttendance);

            scenario.UnitOfWorkMock
                .Setup(u => u._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<AttendanceEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<AttendanceEntity, object>>[]>()))
                .Callback<
                    Expression<Func<AttendanceEntity, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<AttendanceEntity, object>>[]>((filter, trackChanges, _, _) =>
                {
                    capturedFilter = filter;
                    capturedTrackChanges = trackChanges;
                })
                .ReturnsAsync(existingAttendance);

            var result = await scenario.Handler.Handle(new DeleteLocationCommand(LocationId), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Delete operation failed", result.Message);
            Assert.Contains(
                "Cannot delete location because it is referenced by existing attendance records.",
                result.Errors);
            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(new AttendanceEntity { LocationId = LocationId }));
            Assert.False(predicate(new AttendanceEntity { LocationId = LocationId + 1 }));

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationShifts, object>>[]>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.DeleteAsync(It.IsAny<LocationEntity>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenLocationHasAssignedShifts_ShouldReturnFailureAndNotDelete()
        {
            Expression<Func<LocationShifts, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var existing = CreateLocation(id: LocationId);
            var existingShift = new LocationShifts { LocationId = LocationId, ShiftId = 2 };
            var scenario = CreateHandlerScenario(
                existingLocation: existing,
                existingAttendance: null,
                existingLocationShift: existingShift);

            scenario.UnitOfWorkMock
                .Setup(u => u._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationShifts, object>>[]>()))
                .Callback<
                    Expression<Func<LocationShifts, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<LocationShifts, object>>[]>((filter, trackChanges, _, _) =>
                {
                    capturedFilter = filter;
                    capturedTrackChanges = trackChanges;
                })
                .ReturnsAsync(existingShift);

            var result = await scenario.Handler.Handle(new DeleteLocationCommand(LocationId), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Delete operation failed", result.Message);
            Assert.Contains(
                "Cannot delete location because it has assigned shifts.",
                result.Errors);
            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(new LocationShifts { LocationId = LocationId }));
            Assert.False(predicate(new LocationShifts { LocationId = LocationId + 1 }));

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.DeleteAsync(It.IsAny<LocationEntity>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenLocationExistsAndIsUnreferenced_ShouldDeleteAndReturnSuccess()
        {
            var existing = CreateLocation(id: LocationId);
            var scenario = CreateHandlerScenario(existingLocation: existing);

            var result = await scenario.Handler.Handle(new DeleteLocationCommand(LocationId), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(LocationId, result.Data);
            Assert.Equal("Location deleted successfully", result.Message);
            Assert.Null(result.Errors);

            scenario.UnitOfWorkMock.Verify(u => u._LocationRepository.DeleteAsync(existing), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once());
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToAllAsyncCalls()
        {
            var existing = CreateLocation(id: LocationId);
            var scenario = CreateHandlerScenario(existingLocation: existing);
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(new DeleteLocationCommand(LocationId), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.GetByIdAsync(LocationId, cts.Token),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u._AttendanceRepository.GetAsync(
                    It.IsAny<Expression<Func<AttendanceEntity, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<AttendanceEntity, object>>[]>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShifts, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<LocationShifts, object>>[]>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(cts.Token),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenSaveChangesThrowsException_ShouldPropagateException()
        {
            var existing = CreateLocation(id: LocationId);
            var scenario = CreateHandlerScenario(existingLocation: existing);

            scenario.UnitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Database failure"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new DeleteLocationCommand(LocationId), CancellationToken.None));

            Assert.Equal("Database failure", exception.Message);
        }

        #endregion

        #region Validator Tests

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        [InlineData(100)]
        public void Validate_WhenIdIsPositive_ShouldBeValid(int validId)
        {
            var validator = new DeleteLocationCommandValidator();
            var command = new DeleteLocationCommand(validId);

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public void Validate_WhenIdIsZeroOrNegative_ShouldFailValidation(int invalidId)
        {
            var validator = new DeleteLocationCommandValidator();
            var command = new DeleteLocationCommand(invalidId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(DeleteLocationCommand.Id)
                    && e.ErrorMessage == "Location ID must be greater than 0.");
        }

        #endregion
    }
}
