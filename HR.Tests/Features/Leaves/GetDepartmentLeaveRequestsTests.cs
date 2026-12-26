using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Leave.Queries.GetDepartmentLeaveRequests;
using HR.Application.Features.Leaves.Queries.GetDepartmentLeaveRequests;
using HR.Domain.Data.Entities;
using HR.Domain.Data.Entities.Enums;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using EmployeeEntity = HR.Domain.Data.Entities.Employee;
using LeaveEntity = HR.Domain.Data.Entities.Leave;

namespace HR.Tests.Features.Leaves
{
    public class GetDepartmentLeaveRequestsTests
    {
        private const int ManagerId = 7;
        private const int DepartmentId = 5;

        private static (
            GetDepartmentLeaveRequestsQueryHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(
            EmployeeEntity? manager,
            IReadOnlyList<LeaveEntity>? leaves = null,
            int? totalCount = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var items = leaves ?? new List<LeaveEntity>();
            var count = totalCount ?? items.Count;

            unitOfWorkMock
                .Setup(u => u._EmployeeRepository.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(manager);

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

            var handler = new GetDepartmentLeaveRequestsQueryHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static GetDepartmentLeaveRequestsQuery CreateRequest(
            int managerId = ManagerId,
            int pageNumber = 1,
            int pageSize = 10,
            string? searchTerm = null,
            LeaveStatus? status = null,
            int? leaveTypeId = null,
            string? sortBy = "Id",
            bool isDescending = false)
        {
            return new GetDepartmentLeaveRequestsQuery
            {
                ManagerId = managerId,
                PageNumber = pageNumber,
                PageSize = pageSize,
                SearchTerm = searchTerm,
                Status = status,
                LeaveTypeId = leaveTypeId,
                SortBy = sortBy,
                IsDescending = isDescending
            };
        }

        private static EmployeeEntity CreateManager(int id = ManagerId, int departmentId = DepartmentId)
        {
            return new EmployeeEntity
            {
                Id = id,
                FirstName = "Manager",
                LastName = "One",
                DepartmentId = departmentId
            };
        }

        private static LeaveEntity CreateLeave(
            int id = 10,
            int employeeId = 20,
            string firstName = "Ali",
            string lastName = "Hassan",
            int departmentId = DepartmentId,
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
                    LastName = lastName,
                    DepartmentId = departmentId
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
        public async Task Handle_WhenManagerNotFound_ShouldThrowNotFoundExceptionWithoutQueryingLeaves()
        {
            var scenario = CreateHandlerScenario(manager: null);
            using var cts = new CancellationTokenSource();

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(CreateRequest(managerId: 999), cts.Token));

            Assert.Equal("Employee with Id = 999 was not found.", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.GetByIdAsync(999, cts.Token),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenManagerAndDepartmentLeavesExist_ShouldReturnPagedResultAndForwardQueryParameters()
        {
            var leaves = new List<LeaveEntity>
            {
                CreateLeave(id: 1, firstName: "Ali"),
                CreateLeave(id: 2, firstName: "Sara"),
                CreateLeave(id: 3, firstName: "Omar")
            };
            var scenario = CreateHandlerScenario(CreateManager(), leaves, totalCount: 12);
            using var cts = new CancellationTokenSource();

            var request = CreateRequest(
                managerId: ManagerId,
                pageNumber: 2,
                pageSize: 5,
                sortBy: "StartDate",
                isDescending: true);

            var result = await scenario.Handler.Handle(request, cts.Token);

            Assert.True(result.Success);
            Assert.Equal("Department leave requests retrieved successfully", result.Message);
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
        public async Task Handle_WhenDepartmentLeavesExist_ShouldMapAllDtoPropertiesAccurately()
        {
            var leaves = new List<LeaveEntity>
            {
                CreateLeave(
                    id: 10,
                    employeeId: 20,
                    firstName: "Ali",
                    lastName: "Hassan",
                    departmentId: DepartmentId,
                    leaveTypeId: 1,
                    leaveTypeName: "Annual Leave",
                    startDate: new DateOnly(2026, 6, 1),
                    endDate: new DateOnly(2026, 6, 4),
                    status: LeaveStatus.Pending,
                    totalDays: 4)
            };
            var scenario = CreateHandlerScenario(CreateManager(), leaves, totalCount: 1);

            var result = await scenario.Handler.Handle(CreateRequest(), CancellationToken.None);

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
        public async Task Handle_WhenDepartmentHasNoMatchingLeaveRequests_ShouldReturnSuccessWithEmptyPagedResult()
        {
            var scenario = CreateHandlerScenario(CreateManager(), new List<LeaveEntity>(), totalCount: 0);

            var result = await scenario.Handler.Handle(
                CreateRequest(pageNumber: 1, pageSize: 10),
                CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Department leave requests retrieved successfully", result.Message);
            Assert.NotNull(result.Data);
            Assert.Empty(result.Data.Items);
            Assert.Equal(0, result.Data.TotalCount);
            Assert.Equal(0, result.Data.TotalPages);
            Assert.False(result.Data.HasPreviousPage);
            Assert.False(result.Data.HasNextPage);
        }

        [Fact]
        public async Task Handle_WhenNoOptionalFiltersProvided_FilterPredicateShouldEnforceManagerDepartmentIdOnly()
        {
            var scenario = CreateHandlerScenario(CreateManager(departmentId: DepartmentId));
            var getCaptured = CaptureFilter(scenario.UnitOfWorkMock);

            await scenario.Handler.Handle(
                CreateRequest(searchTerm: "   ", status: null, leaveTypeId: null),
                CancellationToken.None);

            var capturedFilter = getCaptured();
            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateLeave(departmentId: DepartmentId, status: LeaveStatus.Pending)));
            Assert.False(predicate(CreateLeave(departmentId: DepartmentId + 1, status: LeaveStatus.Pending)));
        }

        [Fact]
        public async Task Handle_WhenSearchTermProvided_FilterPredicateShouldTrimAndMatchWithinManagerDepartment()
        {
            var scenario = CreateHandlerScenario(CreateManager(departmentId: DepartmentId));
            var getCaptured = CaptureFilter(scenario.UnitOfWorkMock);

            await scenario.Handler.Handle(
                CreateRequest(searchTerm: "  Sick  "),
                CancellationToken.None);

            var capturedFilter = getCaptured();
            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateLeave(departmentId: DepartmentId, firstName: "Sickler", lastName: "Smith", leaveTypeName: "Annual Leave")));
            Assert.True(predicate(CreateLeave(departmentId: DepartmentId, firstName: "John", lastName: "Sickman", leaveTypeName: "Annual Leave")));
            Assert.True(predicate(CreateLeave(departmentId: DepartmentId, firstName: "Ali", lastName: "Hassan", leaveTypeName: "Sick Leave")));
            Assert.False(predicate(CreateLeave(departmentId: DepartmentId + 1, firstName: "Ali", lastName: "Hassan", leaveTypeName: "Sick Leave")));
            Assert.False(predicate(CreateLeave(departmentId: DepartmentId, firstName: "Sara", lastName: "Nour", leaveTypeName: "Annual Leave")));
        }

        [Fact]
        public async Task Handle_WhenStatusAndLeaveTypeIdProvided_FilterPredicateShouldRequireDepartmentStatusAndLeaveType()
        {
            var scenario = CreateHandlerScenario(CreateManager(departmentId: DepartmentId));
            var getCaptured = CaptureFilter(scenario.UnitOfWorkMock);

            await scenario.Handler.Handle(
                CreateRequest(status: LeaveStatus.Approved, leaveTypeId: 1),
                CancellationToken.None);

            var capturedFilter = getCaptured();
            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateLeave(departmentId: DepartmentId, leaveTypeId: 1, status: LeaveStatus.Approved)));
            Assert.False(predicate(CreateLeave(departmentId: DepartmentId + 1, leaveTypeId: 1, status: LeaveStatus.Approved)));
            Assert.False(predicate(CreateLeave(departmentId: DepartmentId, leaveTypeId: 1, status: LeaveStatus.Pending)));
            Assert.False(predicate(CreateLeave(departmentId: DepartmentId, leaveTypeId: 2, status: LeaveStatus.Approved)));
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToBothRepositories()
        {
            var scenario = CreateHandlerScenario(CreateManager());
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(CreateRequest(managerId: ManagerId), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.GetByIdAsync(ManagerId, cts.Token),
                Times.Once());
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
        public async Task Handle_WhenLeaveRepositoryThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario(CreateManager());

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
                () => scenario.Handler.Handle(CreateRequest(), CancellationToken.None));

            Assert.Equal("Database connection failed", exception.Message);
        }

        #endregion

        #region Validator Tests

        [Fact]
        public void Validate_WhenQueryUsesDefaultsWithValidManagerId_ShouldPassValidation()
        {
            var validator = new GetDepartmentLeaveRequestsQueryValidator();
            var query = new GetDepartmentLeaveRequestsQuery { ManagerId = 1 };

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(100)]
        public void Validate_WhenPageSizeAtBoundaries_ShouldPassValidation(int validPageSize)
        {
            var validator = new GetDepartmentLeaveRequestsQueryValidator();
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
            var validator = new GetDepartmentLeaveRequestsQueryValidator();
            var query = CreateRequest(sortBy: validSortBy);

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Validate_WhenOptionalFiltersAreValid_ShouldPassValidation()
        {
            var validator = new GetDepartmentLeaveRequestsQueryValidator();
            var query = CreateRequest(
                managerId: 1,
                leaveTypeId: 2,
                status: LeaveStatus.Pending);

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-50)]
        public void Validate_WhenManagerIdIsZeroOrNegative_ShouldFailValidation(int invalidManagerId)
        {
            var validator = new GetDepartmentLeaveRequestsQueryValidator();
            var query = CreateRequest(managerId: invalidManagerId);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.ManagerId)
                    && e.ErrorMessage == "Manager ID must be greater than 0.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-10)]
        public void Validate_WhenPageNumberIsLessThanOne_ShouldFailValidation(int invalidPageNumber)
        {
            var validator = new GetDepartmentLeaveRequestsQueryValidator();
            var query = CreateRequest(pageNumber: invalidPageNumber);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.PageNumber)
                    && e.ErrorMessage == "Page number must be at least 1.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(101)]
        [InlineData(500)]
        public void Validate_WhenPageSizeIsOutOfRange_ShouldFailValidation(int invalidPageSize)
        {
            var validator = new GetDepartmentLeaveRequestsQueryValidator();
            var query = CreateRequest(pageSize: invalidPageSize);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.PageSize)
                    && e.ErrorMessage == "Page size must be between 1 and 100.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-50)]
        public void Validate_WhenLeaveTypeIdIsZeroOrNegative_ShouldFailValidation(int invalidLeaveTypeId)
        {
            var validator = new GetDepartmentLeaveRequestsQueryValidator();
            var query = CreateRequest(leaveTypeId: invalidLeaveTypeId);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.LeaveTypeId)
                    && e.ErrorMessage == "Leave type ID must be greater than 0.");
        }

        [Theory]
        [InlineData((LeaveStatus)0)]
        [InlineData((LeaveStatus)99)]
        public void Validate_WhenStatusIsInvalidEnum_ShouldFailValidation(LeaveStatus invalidStatus)
        {
            var validator = new GetDepartmentLeaveRequestsQueryValidator();
            var query = CreateRequest(status: invalidStatus);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.Status)
                    && e.ErrorMessage == "Invalid leave status.");
        }

        [Theory]
        [InlineData("InvalidColumn")]
        [InlineData("Reason")]
        [InlineData("Id DESC")]
        public void Validate_WhenSortByIsNotInAllowedColumns_ShouldFailValidation(string invalidSortBy)
        {
            var validator = new GetDepartmentLeaveRequestsQueryValidator();
            var query = CreateRequest(sortBy: invalidSortBy);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.SortBy)
                    && e.ErrorMessage == "SortBy must be one of: Id, StartDate, EndDate, Status, TotalDays.");
        }

        [Fact]
        public void Validate_WhenMultipleFieldsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new GetDepartmentLeaveRequestsQueryValidator();
            var query = CreateRequest(
                managerId: 0,
                pageNumber: 0,
                pageSize: 101,
                leaveTypeId: 0,
                status: (LeaveStatus)99,
                sortBy: "Invalid");

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.ManagerId));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.PageNumber));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.PageSize));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.LeaveTypeId));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.Status));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetDepartmentLeaveRequestsQuery.SortBy));
        }

        #endregion
    }
}
