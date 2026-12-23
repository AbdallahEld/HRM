using HR.Application.Features.Departments.DTOs;
using HR.Application.Features.Departments.Queries.GetAllDepartments;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using DepartmentEntity = HR.Domain.Data.Entities.Department;

namespace HR.Tests.Features.Department
{
    public class GetAllDepartmentsTests
    {
        private static (
            GetAllDepartmentsQueryHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(
            IReadOnlyList<DepartmentEntity>? departments = null,
            int? totalCount = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var items = departments ?? new List<DepartmentEntity>();
            var count = totalCount ?? items.Count;

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()))
                .ReturnsAsync((items, count));

            var handler = new GetAllDepartmentsQueryHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static GetAllDepartmentsQuery CreateRequest(
            int pageNumber = 1,
            int pageSize = 10,
            string? searchTerm = null,
            int? parentDepartmentId = null,
            string? sortBy = "Id",
            bool isDescending = false)
        {
            return new GetAllDepartmentsQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                SearchTerm = searchTerm,
                ParentDepartmentId = parentDepartmentId,
                SortBy = sortBy,
                IsDescending = isDescending
            };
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

        #region Query Handler Tests

        [Fact]
        public async Task Handle_WhenDepartmentsExist_ShouldReturnPagedResultAndForwardQueryParameters()
        {
            var departments = new List<DepartmentEntity>
            {
                CreateDepartment(1, name: "Engineering", costCenter: "ENG-01", headCount: 50),
                CreateDepartment(2, name: "Backend", costCenter: "ENG-BE", headCount: 20, parentDepartmentId: 1, managerId: 10),
                CreateDepartment(3, name: "Frontend", costCenter: "ENG-FE", headCount: 15, parentDepartmentId: 1)
            };
            var scenario = CreateHandlerScenario(departments, totalCount: 12);
            using var cts = new CancellationTokenSource();

            var request = CreateRequest(
                pageNumber: 2,
                pageSize: 5,
                sortBy: "Name",
                isDescending: true);

            var result = await scenario.Handler.Handle(request, cts.Token);

            Assert.True(result.Success);
            Assert.Equal("Departments retrieved successfully", result.Message);
            Assert.Null(result.Errors);
            Assert.NotNull(result.Data);
            Assert.Equal(3, result.Data.Items.Count);
            Assert.Equal(2, result.Data.PageNumber);
            Assert.Equal(5, result.Data.PageSize);
            Assert.Equal(12, result.Data.TotalCount);
            Assert.Equal(3, result.Data.TotalPages);
            Assert.True(result.Data.HasPreviousPage);
            Assert.True(result.Data.HasNextPage);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.GetPagedAsync(
                    2,
                    5,
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>?>(),
                    "Name",
                    true,
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenDepartmentsExist_ShouldMapAllDepartmentPropertiesAccurately()
        {
            var departments = new List<DepartmentEntity>
            {
                CreateDepartment(
                    id: 2,
                    name: "Backend",
                    costCenter: "ENG-BE",
                    headCount: 15,
                    parentDepartmentId: 1,
                    managerId: 10),
                CreateDepartment(
                    id: 1,
                    name: "Engineering",
                    costCenter: "ENG-01",
                    headCount: 0,
                    parentDepartmentId: null,
                    managerId: null)
            };
            var scenario = CreateHandlerScenario(departments, totalCount: 2);

            var result = await scenario.Handler.Handle(new GetAllDepartmentsQuery(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.NotNull(result.Data);
            Assert.Equal(2, result.Data.Items.Count);

            var first = result.Data.Items[0];
            Assert.Equal(2, first.Id);
            Assert.Equal("Backend", first.Name);
            Assert.Equal("ENG-BE", first.CostCenter);
            Assert.Equal(15, first.HeadCount);
            Assert.Equal(1, first.ParentDepartmentId);
            Assert.Equal(10, first.ManagerId);

            var second = result.Data.Items[1];
            Assert.Equal(1, second.Id);
            Assert.Equal("Engineering", second.Name);
            Assert.Equal("ENG-01", second.CostCenter);
            Assert.Equal(0, second.HeadCount);
            Assert.Null(second.ParentDepartmentId);
            Assert.Null(second.ManagerId);
        }

        [Fact]
        public async Task Handle_WhenNoDepartmentsMatch_ShouldReturnSuccessWithEmptyPagedResult()
        {
            var scenario = CreateHandlerScenario(new List<DepartmentEntity>(), totalCount: 0);

            var result = await scenario.Handler.Handle(
                CreateRequest(pageNumber: 1, pageSize: 10),
                CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Departments retrieved successfully", result.Message);
            Assert.NotNull(result.Data);
            Assert.Empty(result.Data.Items);
            Assert.Equal(0, result.Data.TotalCount);
            Assert.Equal(0, result.Data.TotalPages);
            Assert.False(result.Data.HasPreviousPage);
            Assert.False(result.Data.HasNextPage);
        }

        [Fact]
        public async Task Handle_WhenNoFiltersProvided_FilterPredicateShouldMatchAllDepartments()
        {
            Expression<Func<DepartmentEntity, bool>>? capturedFilter = null;
            var scenario = CreateHandlerScenario();

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()))
                .Callback<
                    int,
                    int,
                    Expression<Func<DepartmentEntity, bool>>?,
                    string?,
                    bool,
                    bool,
                    CancellationToken,
                    Expression<Func<DepartmentEntity, object>>[]>((_, _, filter, _, _, _, _, _) => capturedFilter = filter)
                .ReturnsAsync((new List<DepartmentEntity>(), 0));

            await scenario.Handler.Handle(
                CreateRequest(searchTerm: "   ", parentDepartmentId: null),
                CancellationToken.None);

            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateDepartment(1, name: "Engineering", costCenter: "ENG-01", parentDepartmentId: null)));
            Assert.True(predicate(CreateDepartment(2, name: "HR", costCenter: "HR-01", parentDepartmentId: 1)));
        }

        [Fact]
        public async Task Handle_WhenSearchTermProvided_FilterPredicateShouldTrimAndMatchNameOrCostCenter()
        {
            Expression<Func<DepartmentEntity, bool>>? capturedFilter = null;
            var scenario = CreateHandlerScenario();

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()))
                .Callback<
                    int,
                    int,
                    Expression<Func<DepartmentEntity, bool>>?,
                    string?,
                    bool,
                    bool,
                    CancellationToken,
                    Expression<Func<DepartmentEntity, object>>[]>((_, _, filter, _, _, _, _, _) => capturedFilter = filter)
                .ReturnsAsync((new List<DepartmentEntity>(), 0));

            await scenario.Handler.Handle(
                CreateRequest(searchTerm: "  ENG  ", parentDepartmentId: null),
                CancellationToken.None);

            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateDepartment(1, name: "ENG Team", costCenter: "OPS-01")));
            Assert.True(predicate(CreateDepartment(2, name: "Backend", costCenter: "ENG-02")));
            Assert.False(predicate(CreateDepartment(3, name: "Finance", costCenter: "FIN-01")));
        }

        [Fact]
        public async Task Handle_WhenParentDepartmentIdProvided_FilterPredicateShouldMatchOnlyDirectChildren()
        {
            Expression<Func<DepartmentEntity, bool>>? capturedFilter = null;
            var scenario = CreateHandlerScenario();

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()))
                .Callback<
                    int,
                    int,
                    Expression<Func<DepartmentEntity, bool>>?,
                    string?,
                    bool,
                    bool,
                    CancellationToken,
                    Expression<Func<DepartmentEntity, object>>[]>((_, _, filter, _, _, _, _, _) => capturedFilter = filter)
                .ReturnsAsync((new List<DepartmentEntity>(), 0));

            await scenario.Handler.Handle(
                CreateRequest(searchTerm: null, parentDepartmentId: 5),
                CancellationToken.None);

            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateDepartment(10, parentDepartmentId: 5)));
            Assert.False(predicate(CreateDepartment(11, parentDepartmentId: 6)));
            Assert.False(predicate(CreateDepartment(12, parentDepartmentId: null)));
        }

        [Fact]
        public async Task Handle_WhenSearchTermAndParentDepartmentIdBothProvided_FilterPredicateShouldRequireBoth()
        {
            Expression<Func<DepartmentEntity, bool>>? capturedFilter = null;
            var scenario = CreateHandlerScenario();

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()))
                .Callback<
                    int,
                    int,
                    Expression<Func<DepartmentEntity, bool>>?,
                    string?,
                    bool,
                    bool,
                    CancellationToken,
                    Expression<Func<DepartmentEntity, object>>[]>((_, _, filter, _, _, _, _, _) => capturedFilter = filter)
                .ReturnsAsync((new List<DepartmentEntity>(), 0));

            await scenario.Handler.Handle(
                CreateRequest(searchTerm: "Backend", parentDepartmentId: 5),
                CancellationToken.None);

            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateDepartment(10, name: "Backend Team", costCenter: "CC-1", parentDepartmentId: 5)));
            Assert.False(predicate(CreateDepartment(11, name: "Backend Team", costCenter: "CC-2", parentDepartmentId: 6)));
            Assert.False(predicate(CreateDepartment(12, name: "Frontend Team", costCenter: "CC-3", parentDepartmentId: 5)));
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToRepository()
        {
            var scenario = CreateHandlerScenario();
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(new GetAllDepartmentsQuery(), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    cts.Token,
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario();

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()))
                .ThrowsAsync(new InvalidOperationException("Database connection failed"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new GetAllDepartmentsQuery(), CancellationToken.None));

            Assert.Equal("Database connection failed", exception.Message);
        }

        #endregion

        #region Validator Tests

        [Fact]
        public void Validate_WhenQueryUsesDefaults_ShouldPassValidation()
        {
            var validator = new GetAllDepartmentsQueryValidator();
            var query = new GetAllDepartmentsQuery();

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(100)]
        public void Validate_WhenPageSizeAtBoundaries_ShouldPassValidation(int validPageSize)
        {
            var validator = new GetAllDepartmentsQueryValidator();
            var query = CreateRequest(pageSize: validPageSize);

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData("Id")]
        [InlineData("Name")]
        [InlineData("CostCenter")]
        [InlineData("HeadCount")]
        [InlineData("name")]
        [InlineData("headcount")]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_WhenSortByIsAllowedColumnCaseInsensitive_ShouldPassValidation(string? validSortBy)
        {
            var validator = new GetAllDepartmentsQueryValidator();
            var query = CreateRequest(sortBy: validSortBy);

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Validate_WhenParentDepartmentIdIsPositive_ShouldPassValidation()
        {
            var validator = new GetAllDepartmentsQueryValidator();
            var query = CreateRequest(parentDepartmentId: 1);

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-10)]
        public void Validate_WhenPageNumberIsLessThanOne_ShouldFailValidation(int invalidPageNumber)
        {
            var validator = new GetAllDepartmentsQueryValidator();
            var query = CreateRequest(pageNumber: invalidPageNumber);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllDepartmentsQuery.PageNumber)
                    && e.ErrorMessage == "Page number must be at least 1.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(101)]
        [InlineData(500)]
        public void Validate_WhenPageSizeIsOutOfRange_ShouldFailValidation(int invalidPageSize)
        {
            var validator = new GetAllDepartmentsQueryValidator();
            var query = CreateRequest(pageSize: invalidPageSize);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllDepartmentsQuery.PageSize)
                    && e.ErrorMessage == "Page size must be between 1 and 100.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-50)]
        public void Validate_WhenParentDepartmentIdIsZeroOrNegative_ShouldFailValidation(int invalidParentId)
        {
            var validator = new GetAllDepartmentsQueryValidator();
            var query = CreateRequest(parentDepartmentId: invalidParentId);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllDepartmentsQuery.ParentDepartmentId)
                    && e.ErrorMessage == "Parent department ID must be greater than 0.");
        }

        [Theory]
        [InlineData("InvalidColumn")]
        [InlineData("ManagerId")]
        [InlineData("Id DESC")]
        public void Validate_WhenSortByIsNotInAllowedColumns_ShouldFailValidation(string invalidSortBy)
        {
            var validator = new GetAllDepartmentsQueryValidator();
            var query = CreateRequest(sortBy: invalidSortBy);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllDepartmentsQuery.SortBy)
                    && e.ErrorMessage == "SortBy must be one of: Id, Name, CostCenter, HeadCount.");
        }

        [Fact]
        public void Validate_WhenMultipleFieldsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new GetAllDepartmentsQueryValidator();
            var query = CreateRequest(
                pageNumber: 0,
                pageSize: 101,
                parentDepartmentId: 0,
                sortBy: "Invalid");

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllDepartmentsQuery.PageNumber));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllDepartmentsQuery.PageSize));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllDepartmentsQuery.ParentDepartmentId));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllDepartmentsQuery.SortBy));
        }

        #endregion

        #region PagedResult Metadata Tests

        [Theory]
        [InlineData(1, 10, 0, 0, false, false)]
        [InlineData(1, 10, 10, 1, false, false)]
        [InlineData(1, 10, 25, 3, false, true)]
        [InlineData(2, 10, 25, 3, true, true)]
        [InlineData(3, 10, 25, 3, true, false)]
        [InlineData(1, 0, 10, 0, false, false)]
        public void PagedResult_ShouldComputeTotalPagesAndNavigationFlagsAccurately(
            int pageNumber,
            int pageSize,
            int totalCount,
            int expectedTotalPages,
            bool expectedHasPrevious,
            bool expectedHasNext)
        {
            var pagedResult = new PagedResult<DepartmentReadDTO>
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                TotalCount = totalCount
            };

            Assert.Equal(expectedTotalPages, pagedResult.TotalPages);
            Assert.Equal(expectedHasPrevious, pagedResult.HasPreviousPage);
            Assert.Equal(expectedHasNext, pagedResult.HasNextPage);
        }

        #endregion
    }
}
