using HR.Application.Features.Location.Commands.CreateLocation;
using HR.Domain.UnitOfWork;
using Moq;
using LocationEntity = HR.Domain.Data.Entities.Location;

namespace HR.Tests.Features.Location
{
    public class CreateLocationTests
    {
        private static (
            CreateLocationCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario()
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._LocationRepository.AddAsync(It.IsAny<LocationEntity>()))
                .Returns(Task.CompletedTask);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            var handler = new CreateLocationCommandHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static CreateLocationCommand CreateRequest(
            bool isRemote = false,
            string? address = "123 Main Street, Cairo",
            decimal? lat = 30.0444m,
            decimal? lng = 31.2357m)
        {
            return new CreateLocationCommand
            {
                IsRemote = isRemote,
                Address = address,
                Lat = lat,
                Long = lng
            };
        }

        #region Command Tests

        [Fact]
        public void DefaultValues_ShouldInitializeIsRemoteToFalseAndNullablePropertiesToNull()
        {
            var command = new CreateLocationCommand();

            Assert.False(command.IsRemote);
            Assert.Null(command.Address);
            Assert.Null(command.Lat);
            Assert.Null(command.Long);
        }

        #endregion

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenOnSiteLocationCommandIsValid_ShouldTrimAddressAddPersistAndReturnCreatedId()
        {
            var scenario = CreateHandlerScenario();
            LocationEntity? capturedLocation = null;

            scenario.UnitOfWorkMock
                .Setup(u => u._LocationRepository.AddAsync(It.IsAny<LocationEntity>()))
                .Callback<LocationEntity>(loc => capturedLocation = loc)
                .Returns(Task.CompletedTask);

            var request = CreateRequest(
                isRemote: false,
                address: "  123 Main Street, Cairo  ",
                lat: 30.0444m,
                lng: 31.2357m);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Location created successfully", result.Message);
            Assert.Null(result.Errors);
            Assert.NotNull(capturedLocation);
            Assert.Equal(capturedLocation!.Id, result.Data);
            Assert.False(capturedLocation.IsRemote);
            Assert.Equal("123 Main Street, Cairo", capturedLocation.Address);
            Assert.Equal(30.0444m, capturedLocation.Lat);
            Assert.Equal(31.2357m, capturedLocation.Long);

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.AddAsync(It.IsAny<LocationEntity>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenRemoteLocationCommandIncludesPhysicalFields_ShouldClearThemAndReturnSuccess()
        {
            var scenario = CreateHandlerScenario();
            LocationEntity? capturedLocation = null;

            scenario.UnitOfWorkMock
                .Setup(u => u._LocationRepository.AddAsync(It.IsAny<LocationEntity>()))
                .Callback<LocationEntity>(loc => capturedLocation = loc)
                .Returns(Task.CompletedTask);

            var request = CreateRequest(
                isRemote: true,
                address: "123 Main Street, Cairo",
                lat: 30.0444m,
                lng: 31.2357m);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Location created successfully", result.Message);
            Assert.Null(result.Errors);
            Assert.NotNull(capturedLocation);
            Assert.Equal(capturedLocation!.Id, result.Data);
            Assert.True(capturedLocation.IsRemote);
            Assert.Null(capturedLocation.Address);
            Assert.Null(capturedLocation.Lat);
            Assert.Null(capturedLocation.Long);
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToSaveChanges()
        {
            var scenario = CreateHandlerScenario();
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(CreateRequest(), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(cts.Token),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenSaveChangesThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario();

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
            var validator = new CreateLocationCommandValidator();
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
            var validator = new CreateLocationCommandValidator();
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
            var validator = new CreateLocationCommandValidator();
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
            var validator = new CreateLocationCommandValidator();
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
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("          ")]
        public void Validate_WhenOnSiteAddressIsNullEmptyOrWhitespace_ShouldFailValidation(string? invalidAddress)
        {
            var validator = new CreateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, address: invalidAddress);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateLocationCommand.Address)
                    && e.ErrorMessage == "Address is required for on-site locations.");
        }

        [Theory]
        [InlineData("Short")]
        [InlineData("123456789")]
        [InlineData("   123456789   ")]
        public void Validate_WhenOnSiteTrimmedAddressIsShorterThan10Characters_ShouldFailValidation(string shortAddress)
        {
            var validator = new CreateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, address: shortAddress);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateLocationCommand.Address)
                    && e.ErrorMessage == "Address must be at least 10 characters long.");
        }

        [Fact]
        public void Validate_WhenOnSiteAddressExceeds500Characters_ShouldFailValidation()
        {
            var validator = new CreateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, address: new string('A', 501));

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateLocationCommand.Address)
                    && e.ErrorMessage == "Address cannot exceed 500 characters.");
        }

        [Fact]
        public void Validate_WhenOnSiteLatIsNull_ShouldFailValidation()
        {
            var validator = new CreateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, lat: null);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateLocationCommand.Lat)
                    && e.ErrorMessage == "Latitude is required for on-site locations.");
        }

        [Theory]
        [InlineData(-90.0001)]
        [InlineData(-100.0)]
        [InlineData(90.0001)]
        [InlineData(100.0)]
        public void Validate_WhenOnSiteLatIsOutOfRange_ShouldFailValidation(double invalidLat)
        {
            var validator = new CreateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, lat: (decimal)invalidLat);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateLocationCommand.Lat)
                    && e.ErrorMessage == "Latitude must be between -90 and 90.");
        }

        [Fact]
        public void Validate_WhenOnSiteLongIsNull_ShouldFailValidation()
        {
            var validator = new CreateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, lng: null);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateLocationCommand.Long)
                    && e.ErrorMessage == "Longitude is required for on-site locations.");
        }

        [Theory]
        [InlineData(-180.0001)]
        [InlineData(-200.0)]
        [InlineData(180.0001)]
        [InlineData(200.0)]
        public void Validate_WhenOnSiteLongIsOutOfRange_ShouldFailValidation(double invalidLong)
        {
            var validator = new CreateLocationCommandValidator();
            var command = CreateRequest(isRemote: false, lng: (decimal)invalidLong);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateLocationCommand.Long)
                    && e.ErrorMessage == "Longitude must be between -180 and 180.");
        }

        [Fact]
        public void Validate_WhenMultipleOnSiteFieldsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new CreateLocationCommandValidator();
            var command = CreateRequest(
                isRemote: false,
                address: "Short",
                lat: 95m,
                lng: -200m);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateLocationCommand.Address));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateLocationCommand.Lat));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateLocationCommand.Long));
        }

        #endregion
    }
}
