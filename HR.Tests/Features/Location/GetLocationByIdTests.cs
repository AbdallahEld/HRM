using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Location.Queries.GetLocationById;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using LocationEntity = HR.Domain.Data.Entities.Location;

namespace HR.Tests.Features.Location
{
    public class GetLocationByIdTests
    {
        private const int LocationId = 5;

        private static (
            GetLocationByIdQueryHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(LocationEntity? existingLocation)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._LocationRepository.GetAsync(
                    It.IsAny<Expression<Func<LocationEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationEntity, object>>[]>()))
                .ReturnsAsync(existingLocation);

            var handler = new GetLocationByIdQueryHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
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

        #region Query Tests

        [Fact]
        public void Constructor_ShouldInitializeIdProperty()
        {
            var query = new GetLocationByIdQuery(LocationId);

            Assert.Equal(LocationId, query.Id);
        }

        #endregion

        #region Query Handler Tests

        [Fact]
        public async Task Handle_WhenLocationNotFound_ShouldThrowNotFoundException()
        {
            var scenario = CreateHandlerScenario(existingLocation: null);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(new GetLocationByIdQuery(999), CancellationToken.None));

            Assert.Equal("Location with Id = 999 was not found.", exception.Message);
        }

        [Fact]
        public async Task Handle_WhenOnSiteLocationExists_ShouldQueryUntrackedAndReturnMappedLocationReadDTO()
        {
            Expression<Func<LocationEntity, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var existing = CreateLocation(
                id: LocationId,
                isRemote: false,
                address: "123 Main Street, Cairo",
                lat: 30.0444m,
                lng: 31.2357m);
            var scenario = CreateHandlerScenario(existing);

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
                    Expression<Func<LocationEntity, object>>[]>((filter, trackChanges, _, _) =>
                {
                    capturedFilter = filter;
                    capturedTrackChanges = trackChanges;
                })
                .ReturnsAsync(existing);

            var result = await scenario.Handler.Handle(new GetLocationByIdQuery(LocationId), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Location retrieved successfully", result.Message);
            Assert.Null(result.Errors);
            Assert.NotNull(result.Data);
            Assert.Equal(LocationId, result.Data.Id);
            Assert.False(result.Data.IsRemote);
            Assert.Equal("123 Main Street, Cairo", result.Data.Address);
            Assert.Equal(30.0444m, result.Data.Lat);
            Assert.Equal(31.2357m, result.Data.Long);

            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(CreateLocation(id: LocationId)));
            Assert.False(predicate(CreateLocation(id: LocationId + 1)));
        }

        [Fact]
        public async Task Handle_WhenRemoteLocationExists_ShouldMapNullablePropertiesAccurately()
        {
            var existing = CreateLocation(
                id: 6,
                isRemote: true,
                address: null,
                lat: null,
                lng: null);
            var scenario = CreateHandlerScenario(existing);

            var result = await scenario.Handler.Handle(new GetLocationByIdQuery(6), CancellationToken.None);

            Assert.True(result.Success);
            Assert.NotNull(result.Data);
            Assert.Equal(6, result.Data.Id);
            Assert.True(result.Data.IsRemote);
            Assert.Null(result.Data.Address);
            Assert.Null(result.Data.Lat);
            Assert.Null(result.Data.Long);
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToRepository()
        {
            var existing = CreateLocation();
            var scenario = CreateHandlerScenario(existing);
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(new GetLocationByIdQuery(LocationId), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.GetAsync(
                    It.IsAny<Expression<Func<LocationEntity, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<LocationEntity, object>>[]>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario(existingLocation: null);

            scenario.UnitOfWorkMock
                .Setup(u => u._LocationRepository.GetAsync(
                    It.IsAny<Expression<Func<LocationEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationEntity, object>>[]>()))
                .ThrowsAsync(new InvalidOperationException("Database failure"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new GetLocationByIdQuery(LocationId), CancellationToken.None));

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
            var validator = new GetLocationByIdQueryValidator();
            var query = new GetLocationByIdQuery(validId);

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public void Validate_WhenIdIsZeroOrNegative_ShouldFailValidation(int invalidId)
        {
            var validator = new GetLocationByIdQueryValidator();
            var query = new GetLocationByIdQuery(invalidId);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetLocationByIdQuery.Id)
                    && e.ErrorMessage == "Location ID must be greater than 0.");
        }

        #endregion
    }
}
