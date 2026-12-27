using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.LocationShifts.Commands.AssignShiftToLocation;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using LocationEntity = HR.Domain.Data.Entities.Location;
using LocationShiftsEntity = HR.Domain.Data.Entities.LocationShifts;
using ShiftEntity = HR.Domain.Data.Entities.Shift;

namespace HR.Tests.Features.LocationShifts
{
    public class AssignShiftToLocationTests
    {
        private const int ShiftId = 3;
        private const int LocationId = 5;

        private static (
            AssignShiftToLocationCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(
            ShiftEntity? existingShift,
            LocationEntity? existingLocation = null,
            LocationShiftsEntity? existingAssignment = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._ShiftRepository.GetAsync(
                    It.IsAny<Expression<Func<ShiftEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<ShiftEntity, object>>[]>()))
                .ReturnsAsync(existingShift);

            unitOfWorkMock
                .Setup(u => u._LocationRepository.GetAsync(
                    It.IsAny<Expression<Func<LocationEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationEntity, object>>[]>()))
                .ReturnsAsync(existingLocation);

            unitOfWorkMock
                .Setup(u => u._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShiftsEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationShiftsEntity, object>>[]>()))
                .ReturnsAsync(existingAssignment);

            unitOfWorkMock
                .Setup(u => u._LocationShiftsRepositroy.AddAsync(It.IsAny<LocationShiftsEntity>()))
                .Returns(Task.CompletedTask);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            var handler = new AssignShiftToLocationCommandHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static AssignShiftToLocationCommand CreateRequest(
            int shiftId = ShiftId,
            int locationId = LocationId)
        {
            return new AssignShiftToLocationCommand
            {
                ShiftId = shiftId,
                LocationId = locationId
            };
        }

        private static ShiftEntity CreateShift(
            int id = ShiftId,
            string name = "Morning Shift",
            bool isFlexible = true,
            int? requiredHours = 8,
            TimeOnly? startTime = null,
            TimeOnly? endTime = null,
            int gracePeriodMinutes = 15)
        {
            return new ShiftEntity
            {
                Id = id,
                Name = name,
                IsFlexible = isFlexible,
                RequiredHours = requiredHours,
                StartTime = startTime ?? new TimeOnly(9, 0),
                EndTime = endTime ?? new TimeOnly(17, 0),
                GracePeriodMinutes = gracePeriodMinutes
            };
        }

        private static LocationEntity CreateLocation(
            int id = LocationId,
            bool isRemote = false,
            string? address = "123 Main Street, Cairo",
            decimal? lat = 30.0444m,
            decimal? lng = 31.2357m)
        {
            return new LocationEntity
            {
                Id = id,
                IsRemote = isRemote,
                Address = address,
                Lat = lat,
                Long = lng
            };
        }

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenShiftNotFound_ShouldThrowNotFoundExceptionWithoutQueryingLocationOrPersisting()
        {
            var scenario = CreateHandlerScenario(existingShift: null);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(CreateRequest(shiftId: 999, locationId: LocationId), CancellationToken.None));

            Assert.Equal("Shift with Id = 999 was not found.", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.GetAsync(
                    It.IsAny<Expression<Func<LocationEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationEntity, object>>[]>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShiftsEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationShiftsEntity, object>>[]>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u._LocationShiftsRepositroy.AddAsync(It.IsAny<LocationShiftsEntity>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenLocationNotFound_ShouldThrowNotFoundExceptionWithoutCheckingDuplicateOrPersisting()
        {
            var scenario = CreateHandlerScenario(
                existingShift: CreateShift(),
                existingLocation: null);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(CreateRequest(shiftId: ShiftId, locationId: 999), CancellationToken.None));

            Assert.Equal("Location with Id = 999 was not found.", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShiftsEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationShiftsEntity, object>>[]>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u._LocationShiftsRepositroy.AddAsync(It.IsAny<LocationShiftsEntity>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenShiftAlreadyAssignedToLocation_ShouldReturnFailureAndNotPersist()
        {
            Expression<Func<LocationShiftsEntity, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var existingAssignment = new LocationShiftsEntity { ShiftId = ShiftId, LocationId = LocationId };
            var scenario = CreateHandlerScenario(
                existingShift: CreateShift(),
                existingLocation: CreateLocation(),
                existingAssignment: existingAssignment);

            scenario.UnitOfWorkMock
                .Setup(u => u._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShiftsEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationShiftsEntity, object>>[]>()))
                .Callback<
                    Expression<Func<LocationShiftsEntity, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<LocationShiftsEntity, object>>[]>((filter, trackChanges, _, _) =>
                {
                    capturedFilter = filter;
                    capturedTrackChanges = trackChanges;
                })
                .ReturnsAsync(existingAssignment);

            var result = await scenario.Handler.Handle(CreateRequest(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Null(result.Data);
            Assert.Equal("Assignment failed", result.Message);
            Assert.Contains("Shift is already assigned to this location.", result.Errors);
            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(new LocationShiftsEntity { ShiftId = ShiftId, LocationId = LocationId }));
            Assert.False(predicate(new LocationShiftsEntity { ShiftId = ShiftId, LocationId = LocationId + 1 }));
            Assert.False(predicate(new LocationShiftsEntity { ShiftId = ShiftId + 1, LocationId = LocationId }));

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationShiftsRepositroy.AddAsync(It.IsAny<LocationShiftsEntity>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenShiftAndLocationExistAndNotYetAssigned_ShouldAddPersistAndReturnFullMappedDTO()
        {
            Expression<Func<ShiftEntity, bool>>? capturedShiftFilter = null;
            Expression<Func<LocationEntity, bool>>? capturedLocationFilter = null;
            LocationShiftsEntity? capturedLocationShift = null;

            var shift = CreateShift(
                id: ShiftId,
                name: "Morning Shift",
                isFlexible: true,
                requiredHours: 8,
                startTime: new TimeOnly(9, 0),
                endTime: new TimeOnly(17, 0),
                gracePeriodMinutes: 15);
            var location = CreateLocation(
                id: LocationId,
                isRemote: false,
                address: "123 Main Street, Cairo",
                lat: 30.0444m,
                lng: 31.2357m);

            var scenario = CreateHandlerScenario(
                existingShift: shift,
                existingLocation: location,
                existingAssignment: null);

            scenario.UnitOfWorkMock
                .Setup(u => u._ShiftRepository.GetAsync(
                    It.IsAny<Expression<Func<ShiftEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<ShiftEntity, object>>[]>()))
                .Callback<
                    Expression<Func<ShiftEntity, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<ShiftEntity, object>>[]>((filter, _, _, _) => capturedShiftFilter = filter)
                .ReturnsAsync(shift);

            scenario.UnitOfWorkMock
                .Setup(u => u._LocationRepository.GetAsync(
                    It.IsAny<Expression<Func<LocationEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationEntity, object>>[]>()))
                .Callback<
                    Expression<Func<LocationEntity, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<LocationEntity, object>>[]>((filter, _, _, _) => capturedLocationFilter = filter)
                .ReturnsAsync(location);

            scenario.UnitOfWorkMock
                .Setup(u => u._LocationShiftsRepositroy.AddAsync(It.IsAny<LocationShiftsEntity>()))
                .Callback<LocationShiftsEntity>(ls => capturedLocationShift = ls)
                .Returns(Task.CompletedTask);

            var result = await scenario.Handler.Handle(CreateRequest(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Shift assigned to location successfully", result.Message);
            Assert.Null(result.Errors);
            Assert.NotNull(result.Data);

            Assert.NotNull(capturedLocationShift);
            Assert.Equal(ShiftId, capturedLocationShift!.ShiftId);
            Assert.Equal(LocationId, capturedLocationShift.LocationId);

            Assert.Equal(ShiftId, result.Data.Shift.Id);
            Assert.Equal("Morning Shift", result.Data.Shift.Name);
            Assert.True(result.Data.Shift.IsFlexible);
            Assert.Equal(8, result.Data.Shift.RequiredHours);
            Assert.Equal(new TimeOnly(9, 0), result.Data.Shift.StartTime);
            Assert.Equal(new TimeOnly(17, 0), result.Data.Shift.EndTime);
            Assert.Equal(15, result.Data.Shift.GracePeriodMinutes);

            Assert.Equal(LocationId, result.Data.Location.Id);
            Assert.False(result.Data.Location.IsRemote);
            Assert.Equal("123 Main Street, Cairo", result.Data.Location.Address);
            Assert.Equal(30.0444m, result.Data.Location.Lat);
            Assert.Equal(31.2357m, result.Data.Location.Long);

            Assert.NotNull(capturedShiftFilter);
            var shiftPredicate = capturedShiftFilter!.Compile();
            Assert.True(shiftPredicate(CreateShift(id: ShiftId)));
            Assert.False(shiftPredicate(CreateShift(id: ShiftId + 1)));

            Assert.NotNull(capturedLocationFilter);
            var locationPredicate = capturedLocationFilter!.Compile();
            Assert.True(locationPredicate(CreateLocation(id: LocationId)));
            Assert.False(locationPredicate(CreateLocation(id: LocationId + 1)));

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationShiftsRepositroy.AddAsync(It.IsAny<LocationShiftsEntity>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToAllAsyncCalls()
        {
            var scenario = CreateHandlerScenario(
                existingShift: CreateShift(),
                existingLocation: CreateLocation(),
                existingAssignment: null);
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(CreateRequest(), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._ShiftRepository.GetAsync(
                    It.IsAny<Expression<Func<ShiftEntity, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<ShiftEntity, object>>[]>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.GetAsync(
                    It.IsAny<Expression<Func<LocationEntity, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<LocationEntity, object>>[]>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u._LocationShiftsRepositroy.GetAsync(
                    It.IsAny<Expression<Func<LocationShiftsEntity, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<LocationShiftsEntity, object>>[]>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(cts.Token),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenSaveChangesThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario(
                existingShift: CreateShift(),
                existingLocation: CreateLocation(),
                existingAssignment: null);

            scenario.UnitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Database failure"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(CreateRequest(), CancellationToken.None));

            Assert.Equal("Database failure", exception.Message);
        }

        #endregion

        #region Validator Tests

        [Theory]
        [InlineData(1, 1)]
        [InlineData(3, 5)]
        [InlineData(100, 200)]
        public void Validate_WhenShiftIdAndLocationIdArePositive_ShouldBeValid(int shiftId, int locationId)
        {
            var validator = new AssignShiftToLocationCommandValidator();
            var command = CreateRequest(shiftId: shiftId, locationId: locationId);

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public void Validate_WhenShiftIdIsZeroOrNegative_ShouldFailValidation(int invalidShiftId)
        {
            var validator = new AssignShiftToLocationCommandValidator();
            var command = CreateRequest(shiftId: invalidShiftId, locationId: LocationId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(AssignShiftToLocationCommand.ShiftId)
                    && e.ErrorMessage == "Shift ID must be greater than 0.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public void Validate_WhenLocationIdIsZeroOrNegative_ShouldFailValidation(int invalidLocationId)
        {
            var validator = new AssignShiftToLocationCommandValidator();
            var command = CreateRequest(shiftId: ShiftId, locationId: invalidLocationId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(AssignShiftToLocationCommand.LocationId)
                    && e.ErrorMessage == "Location ID must be greater than 0.");
        }

        [Fact]
        public void Validate_WhenBothIdsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new AssignShiftToLocationCommandValidator();
            var command = CreateRequest(shiftId: 0, locationId: -5);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(AssignShiftToLocationCommand.ShiftId));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(AssignShiftToLocationCommand.LocationId));
        }

        #endregion
    }
}
