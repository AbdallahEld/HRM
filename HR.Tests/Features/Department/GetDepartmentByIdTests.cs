using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Departments.Queries.GetDepartmentById;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using DepartmentEntity = HR.Domain.Data.Entities.Department;

namespace HR.Tests.Features.Department
{
    public class GetDepartmentByIdTests
    {
        private static (
            GetDepartmentByIdQueryHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(DepartmentEntity? department = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()))
                .ReturnsAsync(department);

            var handler = new GetDepartmentByIdQueryHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static DepartmentEntity CreateDepartment(
            int id,
            string name = "Engineering",
            string costCenter = "ENG-01",
            int headCount = 20,
            int? parentDepartmentId = null,
            int? managerId = null)
        {
            return new DepartmentEntity
            {
                Id = id,
                Name = name,
                CostCenter = costCenter,
                HeadCount = headCount,
                ParentDepartmentId = parentDepartmentId,
                ManagerId = managerId
            };
        }

        #region Query Tests

        [Fact]
        public void Constructor_ShouldInitializeIdProperty()
        {
            var query = new GetDepartmentByIdQuery(5);

            Assert.Equal(5, query.Id);
        }

        #endregion

        #region Query Handler Tests

        [Fact]
        public async Task Handle_WhenDepartmentExistsWithAllFields_ShouldReturnSuccessAndMappedDto()
        {
            var department = CreateDepartment(
                id: 5,
                name: "Backend",
                costCenter: "ENG-BE",
                headCount: 15,
                parentDepartmentId: 1,
                managerId: 10);
            var scenario = CreateHandlerScenario(department);
            using var cts = new CancellationTokenSource();

            var result = await scenario.Handler.Handle(new GetDepartmentByIdQuery(5), cts.Token);

            Assert.True(result.Success);
            Assert.Equal("Department retrieved successfully", result.Message);
            Assert.Null(result.Errors);
            Assert.NotNull(result.Data);
            Assert.Equal(5, result.Data.Id);
            Assert.Equal("Backend", result.Data.Name);
            Assert.Equal("ENG-BE", result.Data.CostCenter);
            Assert.Equal(15, result.Data.HeadCount);
            Assert.Equal(1, result.Data.ParentDepartmentId);
            Assert.Equal(10, result.Data.ManagerId);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.GetAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenDepartmentExistsWithNullOptionalFields_ShouldMapNullFieldsAccurately()
        {
            var department = CreateDepartment(
                id: 1,
                name: "Engineering",
                costCenter: "ENG-01",
                headCount: 0,
                parentDepartmentId: null,
                managerId: null);
            var scenario = CreateHandlerScenario(department);

            var result = await scenario.Handler.Handle(new GetDepartmentByIdQuery(1), CancellationToken.None);

            Assert.True(result.Success);
            Assert.NotNull(result.Data);
            Assert.Equal(1, result.Data.Id);
            Assert.Equal("Engineering", result.Data.Name);
            Assert.Equal("ENG-01", result.Data.CostCenter);
            Assert.Equal(0, result.Data.HeadCount);
            Assert.Null(result.Data.ParentDepartmentId);
            Assert.Null(result.Data.ManagerId);
        }

        [Fact]
        public async Task Handle_ShouldQueryDepartmentByRequestedIdWithNoTracking()
        {
            Expression<Func<DepartmentEntity, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var department = CreateDepartment(id: 5);
            var scenario = CreateHandlerScenario(department);

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()))
                .Callback<
                    Expression<Func<DepartmentEntity, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<DepartmentEntity, object>>[]>((filter, trackChanges, _, _) =>
                {
                    capturedFilter = filter;
                    capturedTrackChanges = trackChanges;
                })
                .ReturnsAsync(department);

            await scenario.Handler.Handle(new GetDepartmentByIdQuery(5), CancellationToken.None);

            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(CreateDepartment(5)));
            Assert.False(predicate(CreateDepartment(6)));
            Assert.False(predicate(CreateDepartment(0)));
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToRepository()
        {
            var scenario = CreateHandlerScenario(CreateDepartment(id: 5));
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(new GetDepartmentByIdQuery(5), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.GetAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenDepartmentDoesNotExist_ShouldThrowNotFoundException()
        {
            var scenario = CreateHandlerScenario(department: null);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(new GetDepartmentByIdQuery(999), CancellationToken.None));

            Assert.Equal("Department with Id = 999 was not found.", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.GetAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    false,
                    CancellationToken.None,
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario();

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()))
                .ThrowsAsync(new InvalidOperationException("Database connection failed"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new GetDepartmentByIdQuery(5), CancellationToken.None));

            Assert.Equal("Database connection failed", exception.Message);
        }

        #endregion

        #region Validator Tests

        [Theory]
        [InlineData(1)]
        [InlineData(42)]
        [InlineData(int.MaxValue)]
        public void Validate_WhenIdIsPositive_ShouldPassValidation(int validId)
        {
            var validator = new GetDepartmentByIdQueryValidator();
            var query = new GetDepartmentByIdQuery(validId);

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
            var validator = new GetDepartmentByIdQueryValidator();
            var query = new GetDepartmentByIdQuery(invalidId);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetDepartmentByIdQuery.Id)
                    && e.ErrorMessage == "Department ID must be greater than 0.");
        }

        #endregion
    }
}
