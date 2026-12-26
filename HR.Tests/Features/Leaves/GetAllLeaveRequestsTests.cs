using HR.Application.Features.Leaves.Queries.GetAllLeaveRequests;
using HR.Domain.Data.Entities;
using HR.Domain.Data.Entities.Enums;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using EmployeeEntity = HR.Domain.Data.Entities.Employee;
using LeaveEntity = HR.Domain.Data.Entities.Leave;

namespace HR.Tests.Features.Leaves
{
    public class GetAllLeaveRequestsTests
    {
        private static (
            GetAllLeaveRequestsQueryHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(
            IReadOnlyList<LeaveEntity>? leaves = null,
            int? totalCount = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var items = leaves ?? new List<LeaveEntity>();
            var count = totalCount ?? items.Count;

            unitOfWorkMock
                .Setup(u => u._LeaveRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()))
                .ReturnsAsync((items, count));

            var handler = new GetAllLeaveRequestsQueryHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static GetAllLeaveRequestsQuery CreateRequest(
            int pageNumber = 1,
            int pageSize = 10,
            string? searchTerm = null,
            LeaveStatus? status = null,
            int? employeeId = null,
            int? leaveTypeId = null,
            string? sortBy = "Id",
            bool isDescending = false)
        {
            return new GetAllLeaveRequestsQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                SearchTerm = searchTerm,
                Status = status,
                EmployeeId = employeeId,
                LeaveTypeId = leaveTypeId,
                SortBy = sortBy,
                IsDescending = isDescending
            };
        }

        private static LeaveEntity CreateLeave(
            int id = 10,
            int employeeId = 20,
            string firstName = "Ali",
            string lastName = "Hassan",
            int leaveTypeId = 1,
            string leaveTypeName = "Annual Leave",
            DateOnly? startDate = null,
            DateOnly? endDate = null,
            LeaveStatus status = LeaveStatus.Pending,
            int totalDays = 4)
        {
            return new LeaveEntity
            {
                Id = id,
                EmployeeId = employeeId,
                Employee = new EmployeeEntity
                {
                    Id = employeeId,
                    FirstName = firstName,
                    LastName = lastName
                },
                LeaveTypeId = leaveTypeId,
                LeaveType = new LeaveType
                {
                    Id = leaveTypeId,
                    Name = leaveTypeName
                },
                StartDate = startDate ?? new DateOnly(2026, 6, 1),
                EndDate = endDate ?? new DateOnly(2026, 6, 4),
                Status = status,
                TotalDays = totalDays,
                Reason = "Vacation"
            };
        }

        private static Func<Expression<Func<LeaveEntity, bool>>?> CaptureFilter(Mock<IUnitOfWork> unitOfWorkMock)
        {
            Expression<Func<LeaveEntity, bool>>? captured = null;

            unitOfWorkMock
                .Setup(u => u._LeaveRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()))
                .Callback<
                    int,
                    int,
                    Expression<Func<LeaveEntity, bool>>?,
                    string?,
                    bool,
                    bool,
                    CancellationToken,
                    Expression<Func<LeaveEntity, object>>[]>((_, _, filter, _, _, _, _, _) => captured = filter)
                .ReturnsAsync((new List<LeaveEntity>(), 0));

            return () => captured;
        }

        #region Query Handler Tests

        [Fact]
        public async Task Handle_WhenLeaveRequestsExist_ShouldReturnPagedResultAndForwardQueryParameters()
        {
            var leaves = new List<LeaveEntity>
            {
                CreateLeave(id: 1, firstName: "Ali"),
                CreateLeave(id: 2, firstName: "Sara"),
                CreateLeave(id: 3, firstName: "Omar")
            };
            var scenario = CreateHandlerScenario(leaves, totalCount: 12);
            using var cts = new CancellationTokenSource();

            var request = CreateRequest(
                pageNumber: 2,
                pageSize: 5,
                sortBy: "StartDate",
                isDescending: true);

            var result = await scenario.Handler.Handle(request, cts.Token);

            Assert.True(result.Success);
            Assert.Equal("Leave requests retrieved successfully", result.Message);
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
                u => u._LeaveRepository.GetPagedAsync(
                    2,
                    5,
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    "StartDate",
                    true,
                    false,
                    cts.Token,
                    It.Is<Expression<Func<LeaveEntity, object>>[]>(inc => inc.Length == 2)),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenLeaveRequestsExist_ShouldMapAllDtoPropertiesAccurately()
        {
            var leaves = new List<LeaveEntity>
            {
                CreateLeave(
                    id: 10,
                    employeeId: 20,
                    firstName: "Ali",
                    lastName: "Hassan",
                    leaveTypeId: 1,
                    leaveTypeName: "Annual Leave",
                    startDate: new DateOnly(2026, 6, 1),
                    endDate: new DateOnly(2026, 6, 4),
                    status: LeaveStatus.Pending,
                    totalDays: 4)
            };
            var scenario = CreateHandlerScenario(leaves, totalCount: 1);

            var result = await scenario.Handler.Handle(new GetAllLeaveRequestsQuery(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.NotNull(result.Data);
            Assert.Single(result.Data.Items);

            var dto = result.Data.Items[0];
            Assert.Equal(10, dto.Id);
            Assert.Equal(20, dto.EmployeeId);
            Assert.Equal("Ali Hassan", dto.EmployeeName);
            Assert.Equal("Annual Leave", dto.LeaveType);
            Assert.Equal(new DateOnly(2026, 6, 1), dto.StartDate);
            Assert.Equal(new DateOnly(2026, 6, 4), dto.EndDate);
            Assert.Equal(LeaveStatus.Pending, dto.Status);
            Assert.Equal(4, dto.TotalWorkingDays);
        }

        [Fact]
        public async Task Handle_WhenNoLeaveRequestsMatch_ShouldReturnSuccessWithEmptyPagedResult()
        {
            var scenario = CreateHandlerScenario(new List<LeaveEntity>(), totalCount: 0);

            var result = await scenario.Handler.Handle(
                CreateRequest(pageNumber: 1, pageSize: 10),
                CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Leave requests retrieved successfully", result.Message);
            Assert.NotNull(result.Data);
            Assert.Empty(result.Data.Items);
            Assert.Equal(0, result.Data.TotalCount);
            Assert.Equal(0, result.Data.TotalPages);
            Assert.False(result.Data.HasPreviousPage);
            Assert.False(result.Data.HasNextPage);
        }

        [Fact]
        public async Task Handle_WhenNoFiltersProvided_FilterPredicateShouldMatchAllLeaveRequests()
        {
            var scenario = CreateHandlerScenario();
            var getCaptured = CaptureFilter(scenario.UnitOfWorkMock);

            await scenario.Handler.Handle(
                CreateRequest(searchTerm: "   ", status: null, employeeId: null, leaveTypeId: null),
                CancellationToken.None);

            var capturedFilter = getCaptured();
            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateLeave(employeeId: 1, leaveTypeId: 1, status: LeaveStatus.Pending)));
            Assert.True(predicate(CreateLeave(employeeId: 2, leaveTypeId: 3, status: LeaveStatus.Rejected)));
        }

        [Fact]
        public async Task Handle_WhenSearchTermProvided_FilterPredicateShouldTrimAndMatchEmployeeNameOrLeaveType()
        {
            var scenario = CreateHandlerScenario();
            var getCaptured = CaptureFilter(scenario.UnitOfWorkMock);

            await scenario.Handler.Handle(
                CreateRequest(searchTerm: "  Sick  "),
                CancellationToken.None);

            var capturedFilter = getCaptured();
            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateLeave(firstName: "Sickler", lastName: "Smith", leaveTypeName: "Annual Leave")));
            Assert.True(predicate(CreateLeave(firstName: "John", lastName: "Sickman", leaveTypeName: "Annual Leave")));
            Assert.True(predicate(CreateLeave(firstName: "Ali", lastName: "Hassan", leaveTypeName: "Sick Leave")));
            Assert.False(predicate(CreateLeave(firstName: "Sara", lastName: "Nour", leaveTypeName: "Annual Leave")));
        }

        [Fact]
        public async Task Handle_WhenStatusEmployeeIdAndLeaveTypeIdProvided_FilterPredicateShouldRequireAll()
        {
            var scenario = CreateHandlerScenario();
            var getCaptured = CaptureFilter(scenario.UnitOfWorkMock);

            await scenario.Handler.Handle(
                CreateRequest(status: LeaveStatus.Approved, employeeId: 20, leaveTypeId: 1),
                CancellationToken.None);

            var capturedFilter = getCaptured();
            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateLeave(employeeId: 20, leaveTypeId: 1, status: LeaveStatus.Approved)));
            Assert.False(predicate(CreateLeave(employeeId: 20, leaveTypeId: 1, status: LeaveStatus.Pending)));
            Assert.False(predicate(CreateLeave(employeeId: 21, leaveTypeId: 1, status: LeaveStatus.Approved)));
            Assert.False(predicate(CreateLeave(employeeId: 20, leaveTypeId: 2, status: LeaveStatus.Approved)));
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToRepository()
        {
            var scenario = CreateHandlerScenario();
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(new GetAllLeaveRequestsQuery(), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    cts.Token,
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario();

            scenario.UnitOfWorkMock
                .Setup(u => u._LeaveRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()))
                .ThrowsAsync(new InvalidOperationException("Database connection failed"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new GetAllLeaveRequestsQuery(), CancellationToken.None));

            Assert.Equal("Database connection failed", exception.Message);
        }

        #endregion

        #region Validator Tests

        [Fact]
        public void Validate_WhenQueryUsesDefaults_ShouldPassValidation()
        {
            var validator = new GetAllLeaveRequestsQueryValidator();
            var query = new GetAllLeaveRequestsQuery();

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(100)]
        public void Validate_WhenPageSizeAtBoundaries_ShouldPassValidation(int validPageSize)
        {
            var validator = new GetAllLeaveRequestsQueryValidator();
            var query = CreateRequest(pageSize: validPageSize);

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData("Id")]
        [InlineData("StartDate")]
        [InlineData("EndDate")]
        [InlineData("Status")]
        [InlineData("TotalDays")]
        [InlineData("startdate")]
        [InlineData("totaldays")]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_WhenSortByIsAllowedColumnCaseInsensitive_ShouldPassValidation(string? validSortBy)
        {
            var validator = new GetAllLeaveRequestsQueryValidator();
            var query = CreateRequest(sortBy: validSortBy);

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Validate_WhenOptionalFiltersAreValid_ShouldPassValidation()
        {
            var validator = new GetAllLeaveRequestsQueryValidator();
            var query = CreateRequest(
                employeeId: 1,
                leaveTypeId: 2,
                status: LeaveStatus.Pending);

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
            var validator = new GetAllLeaveRequestsQueryValidator();
            var query = CreateRequest(pageNumber: invalidPageNumber);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.PageNumber)
                    && e.ErrorMessage == "Page number must be at least 1.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(101)]
        [InlineData(500)]
        public void Validate_WhenPageSizeIsOutOfRange_ShouldFailValidation(int invalidPageSize)
        {
            var validator = new GetAllLeaveRequestsQueryValidator();
            var query = CreateRequest(pageSize: invalidPageSize);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.PageSize)
                    && e.ErrorMessage == "Page size must be between 1 and 100.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-50)]
        public void Validate_WhenEmployeeIdIsZeroOrNegative_ShouldFailValidation(int invalidEmployeeId)
        {
            var validator = new GetAllLeaveRequestsQueryValidator();
            var query = CreateRequest(employeeId: invalidEmployeeId);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.EmployeeId)
                    && e.ErrorMessage == "Employee ID must be greater than 0.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-50)]
        public void Validate_WhenLeaveTypeIdIsZeroOrNegative_ShouldFailValidation(int invalidLeaveTypeId)
        {
            var validator = new GetAllLeaveRequestsQueryValidator();
            var query = CreateRequest(leaveTypeId: invalidLeaveTypeId);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.LeaveTypeId)
                    && e.ErrorMessage == "Leave type ID must be greater than 0.");
        }

        [Theory]
        [InlineData((LeaveStatus)0)]
        [InlineData((LeaveStatus)99)]
        public void Validate_WhenStatusIsInvalidEnum_ShouldFailValidation(LeaveStatus invalidStatus)
        {
            var validator = new GetAllLeaveRequestsQueryValidator();
            var query = CreateRequest(status: invalidStatus);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.Status)
                    && e.ErrorMessage == "Invalid leave status.");
        }

        [Theory]
        [InlineData("InvalidColumn")]
        [InlineData("Reason")]
        [InlineData("Id DESC")]
        public void Validate_WhenSortByIsNotInAllowedColumns_ShouldFailValidation(string invalidSortBy)
        {
            var validator = new GetAllLeaveRequestsQueryValidator();
            var query = CreateRequest(sortBy: invalidSortBy);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.SortBy)
                    && e.ErrorMessage == "SortBy must be one of: Id, StartDate, EndDate, Status, TotalDays.");
        }

        [Fact]
        public void Validate_WhenMultipleFieldsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new GetAllLeaveRequestsQueryValidator();
            var query = CreateRequest(
                pageNumber: 0,
                pageSize: 101,
                employeeId: 0,
                leaveTypeId: 0,
                status: (LeaveStatus)99,
                sortBy: "Invalid");

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.PageNumber));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.PageSize));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.EmployeeId));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.LeaveTypeId));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.Status));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllLeaveRequestsQuery.SortBy));
        }

        #endregion
    }
}
