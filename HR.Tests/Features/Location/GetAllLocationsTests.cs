using HR.Application.Features.Location.DTOs;
using HR.Application.Features.Location.Queries.GetAllLocations;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using LocationEntity = HR.Domain.Data.Entities.Location;

namespace HR.Tests.Features.Location
{
    public class GetAllLocationsTests
    {
        private static (
            GetAllLocationsQueryHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(IReadOnlyList<LocationEntity> locations)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._LocationRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LocationEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationEntity, object>>[]>()))
                .ReturnsAsync(locations);

            var handler = new GetAllLocationsQueryHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static LocationEntity CreateLocation(
            int id,
            bool isRemote,
            string? address,
            decimal? lat,
            decimal? lng)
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

        #region Query Handler Tests

        [Fact]
        public async Task Handle_WhenLocationsExist_ShouldReturnMaterializedMappedLocationReadDTOs()
        {
            var locations = new List<LocationEntity>
            {
                CreateLocation(
                    id: 1,
                    isRemote: false,
                    address: "123 Main Street, Cairo",
                    lat: 30.0444m,
                    lng: 31.2357m),
                CreateLocation(
                    id: 2,
                    isRemote: true,
                    address: null,
                    lat: null,
                    lng: null)
            };

            var scenario = CreateHandlerScenario(locations);

            var result = await scenario.Handler.Handle(new GetAllLocationsQuery(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Locations retrieved successfully", result.Message);
            Assert.Null(result.Errors);

            var items = Assert.IsType<List<LocationReadDTO>>(result.Data);
            Assert.Equal(2, items.Count);

            Assert.Equal(1, items[0].Id);
            Assert.False(items[0].IsRemote);
            Assert.Equal("123 Main Street, Cairo", items[0].Address);
            Assert.Equal(30.0444m, items[0].Lat);
            Assert.Equal(31.2357m, items[0].Long);

            Assert.Equal(2, items[1].Id);
            Assert.True(items[1].IsRemote);
            Assert.Null(items[1].Address);
            Assert.Null(items[1].Lat);
            Assert.Null(items[1].Long);

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.GetAllAsync(
                    null,
                    nameof(LocationEntity.Id),
                    false,
                    false,
                    CancellationToken.None,
                    It.IsAny<Expression<Func<LocationEntity, object>>[]>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenNoLocationsExist_ShouldReturnEmptySuccessResponse()
        {
            var scenario = CreateHandlerScenario(new List<LocationEntity>());

            var result = await scenario.Handler.Handle(new GetAllLocationsQuery(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Locations retrieved successfully", result.Message);
            Assert.Null(result.Errors);

            var items = Assert.IsType<List<LocationReadDTO>>(result.Data);
            Assert.Empty(items);
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToRepository()
        {
            var scenario = CreateHandlerScenario(new List<LocationEntity>());
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(new GetAllLocationsQuery(), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._LocationRepository.GetAllAsync(
                    null,
                    nameof(LocationEntity.Id),
                    false,
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<LocationEntity, object>>[]>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario(new List<LocationEntity>());

            scenario.UnitOfWorkMock
                .Setup(u => u._LocationRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LocationEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LocationEntity, object>>[]>()))
                .ThrowsAsync(new InvalidOperationException("Database failure"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new GetAllLocationsQuery(), CancellationToken.None));

            Assert.Equal("Database failure", exception.Message);
        }

        #endregion
    }
}
