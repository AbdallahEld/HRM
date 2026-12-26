using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Location.Commands.UpdateLocation;
using HR.Domain.UnitOfWork;
using Moq;
using LocationEntity = HR.Domain.Data.Entities.Location;

namespace HR.Tests.Features.Location
{
    public class UpdateLocationTests
    {
        private const int LocationId = 5;

        private static (
            UpdateLocationCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(LocationEntity? existingLocation)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._LocationRepository.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(existingLocation);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            var handler = new UpdateLocationCommandHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static UpdateLocationCommand CreateRequest(
            int id = LocationId,
            bool isRemote = false,
            string? address = "123 Main Street, Cairo",
            decimal? lat = 30.0444m,
            decimal? lng = 31.2357m)
        {
            return new UpdateLocationCommand
            {
                Id = id,
                IsRemote = isRemote,
                Address = address,
                Lat = lat,
                Long = lng
            };
        }

        private static LocationEntity CreateLocation(
            int id = LocationId,
            bool isRemote = false,
            string? address = "Old Address, Cairo",
            decimal? lat = 30.0m,
            decimal? lng = 31.0m)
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
        public async Task Handle_WhenLocationNotFound_ShouldThrowNotFoundExceptionAndNotPersist()
        {
            var scenario = CreateHandlerScenario(existingLocation: null);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(CreateRequest(id: 999), CancellationToken.None));

            Assert.Equal("Location with Id = 999 was not found.", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.UpdateAsync(It.IsAny<LocationEntity>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenUpdatingToOnSite_ShouldTrimAddressUpdateAllPropertiesAndReturnSuccess()
        {
            var existing = CreateLocation(
                id: LocationId,
                isRemote: true,
                address: null,
                lat: null,
                lng: null);
            var scenario = CreateHandlerScenario(existing);

            var request = CreateRequest(
                id: LocationId,
                isRemote: false,
                address: "  123 Main Street, Cairo  ",
                lat: 30.0444m,
                lng: 31.2357m);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(LocationId, result.Data);
            Assert.Equal($"Location with Id: {LocationId} successfully updated", result.Message);
            Assert.Null(result.Errors);
            Assert.False(existing.IsRemote);
            Assert.Equal("123 Main Street, Cairo", existing.Address);
            Assert.Equal(30.0444m, existing.Lat);
            Assert.Equal(31.2357m, existing.Long);

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.UpdateAsync(existing),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenSwitchingToRemoteWithPhysicalFieldsProvided_ShouldClearPhysicalFieldsAndReturnSuccess()
        {
            var existing = CreateLocation(
                id: LocationId,
                isRemote: false,
                address: "Old Address, Cairo",
                lat: 30.0m,
                lng: 31.0m);
            var scenario = CreateHandlerScenario(existing);

            var request = CreateRequest(
                id: LocationId,
                isRemote: true,
                address: "123 Main Street, Cairo",
                lat: 30.0444m,
                lng: 31.2357m);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(LocationId, result.Data);
            Assert.True(existing.IsRemote);
            Assert.Null(existing.Address);
            Assert.Null(existing.Lat);
            Assert.Null(existing.Long);

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.UpdateAsync(existing),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToGetByIdAndSaveChanges()
        {
            var existing = CreateLocation(id: LocationId);
            var scenario = CreateHandlerScenario(existing);
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(CreateRequest(id: LocationId), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.GetByIdAsync(LocationId, cts.Token),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(cts.Token),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenSaveChangesThrowsException_ShouldPropagateException()
        {
            var existing = CreateLocation(id: LocationId);
            var scenario = CreateHandlerScenario(existing);

            scenario.UnitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Database failure"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(CreateRequest(), CancellationToken.None));

            Assert.Equal("Database failure", exception.Message);
        }

        #endregion

        #region Validator Tests

        [Fact]
        public void Validate_WhenOnSiteCommandHasValidAddressAndCoordinates_ShouldPassValidation()
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest();

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(10, -90.0, -180.0)]
        [InlineData(500, 90.0, 180.0)]
        [InlineData(10, 0.0, 0.0)]
        public void Validate_WhenOnSiteAddressAndCoordinatesAreAtBoundaries_ShouldPassValidation(
            int addressLength,
            double lat,
            double lng)
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(
                isRemote: false,
                address: new string('A', addressLength),
                lat: (decimal)lat,
                lng: (decimal)lng);

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Validate_WhenIsRemoteIsTrue_ShouldPassWithoutAddressOrCoordinates()
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(
                isRemote: true,
                address: null,
                lat: null,
                lng: null);

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Validate_WhenIsRemoteIsTrueWithOutOfRangeOrShortPhysicalFields_ShouldSkipOnSiteRules()
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(
                isRemote: true,
                address: "Short",
                lat: 999m,
                lng: -999m);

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
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(id: invalidId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLocationCommand.Id)
                    && e.ErrorMessage == "Location ID must be greater than 0.");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("          ")]
        public void Validate_WhenOnSiteAddressIsNullEmptyOrWhitespace_ShouldFailValidation(string? invalidAddress)
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, address: invalidAddress);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLocationCommand.Address)
                    && e.ErrorMessage == "Address is required for on-site locations.");
        }

        [Theory]
        [InlineData("Short")]
        [InlineData("123456789")]
        [InlineData("   123456789   ")]
        public void Validate_WhenOnSiteTrimmedAddressIsShorterThan10Characters_ShouldFailValidation(string shortAddress)
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, address: shortAddress);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLocationCommand.Address)
                    && e.ErrorMessage == "Address must be at least 10 characters long.");
        }

        [Fact]
        public void Validate_WhenOnSiteAddressExceeds500Characters_ShouldFailValidation()
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, address: new string('A', 501));

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLocationCommand.Address)
                    && e.ErrorMessage == "Address cannot exceed 500 characters.");
        }

        [Fact]
        public void Validate_WhenOnSiteLatIsNull_ShouldFailValidation()
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, lat: null);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLocationCommand.Lat)
                    && e.ErrorMessage == "Latitude is required for on-site locations.");
        }

        [Theory]
        [InlineData(-90.0001)]
        [InlineData(-100.0)]
        [InlineData(90.0001)]
        [InlineData(100.0)]
        public void Validate_WhenOnSiteLatIsOutOfRange_ShouldFailValidation(double invalidLat)
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, lat: (decimal)invalidLat);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLocationCommand.Lat)
                    && e.ErrorMessage == "Latitude must be between -90 and 90.");
        }

        [Fact]
        public void Validate_WhenOnSiteLongIsNull_ShouldFailValidation()
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, lng: null);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLocationCommand.Long)
                    && e.ErrorMessage == "Longitude is required for on-site locations.");
        }

        [Theory]
        [InlineData(-180.0001)]
        [InlineData(-200.0)]
        [InlineData(180.0001)]
        [InlineData(200.0)]
        public void Validate_WhenOnSiteLongIsOutOfRange_ShouldFailValidation(double invalidLong)
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, lng: (decimal)invalidLong);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLocationCommand.Long)
                    && e.ErrorMessage == "Longitude must be between -180 and 180.");
        }

        [Fact]
        public void Validate_WhenMultipleFieldsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new UpdateLocationCommandValidator();
            var command = CreateRequest(
                id: 0,
                isRemote: false,
                address: "Short",
                lat: 95m,
                lng: -200m);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateLocationCommand.Id));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateLocationCommand.Address));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateLocationCommand.Lat));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateLocationCommand.Long));
        }

        #endregion
    }
}
