using HR.Application.Features.Employee.Queries.GetAllEmployees;
using HR.Domain.Data.Entities.Enums;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using EmployeeEntity = HR.Domain.Data.Entities.Employee;

namespace HR.Tests.Features.Employee
{
    public class GetAllEmployeesTests
    {
        private static (
            GetAllEmployeesQueryHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(
            IReadOnlyList<EmployeeEntity>? employees = null,
            int? totalCount = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var items = employees ?? new List<EmployeeEntity>();
            var count = totalCount ?? items.Count;

            unitOfWorkMock
                .Setup(u => u._EmployeeRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()))
                .ReturnsAsync((items, count));

            var handler = new GetAllEmployeesQueryHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static GetAllEmployeesQuery CreateRequest(
            int pageNumber = 1,
            int pageSize = 10,
            string? searchTerm = null,
            int? departmentId = null,
            EmploymentStatus? employmentStatus = null,
            EmploymentType? employmentType = null,
            string? sortBy = "Id",
            bool isDescending = false)
        {
            return new GetAllEmployeesQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                SearchTerm = searchTerm,
                DepartmentId = departmentId,
                EmploymentStatus = employmentStatus,
                EmploymentType = employmentType,
                SortBy = sortBy,
                IsDescending = isDescending
            };
        }

        private static EmployeeEntity CreateEmployee(
            int id,
            string firstName = "John",
            string lastName = "Doe",
            DateOnly? dateOfBirth = null,
            Gender gender = Gender.Male,
            string phoneNumber = "01012345678",
            string nationalId = "12345678901234",
            EmploymentType employmentType = EmploymentType.FullTime,
            EmploymentStatus employmentStatus = EmploymentStatus.Active,
            DateTime? probationEndDate = null,
            decimal? baseSalary = 15000m,
            decimal? hourlyRate = 85.23m,
            string position = "Software Engineer",
            DateOnly? hireDate = null,
            string nationality = "Egyptian",
            int? managerId = 2,
            int departmentId = 5,
            int defaultShiftId = 1)
        {
            return new EmployeeEntity
            {
                Id = id,
                FirstName = firstName,
                LastName = lastName,
                DateOfBirth = dateOfBirth ?? new DateOnly(1995, 5, 10),
                Gender = gender,
                PhoneNumber = phoneNumber,
                NationalId = nationalId,
                EmploymentType = employmentType,
                EmploymentStatus = employmentStatus,
                ProbationEndDate = probationEndDate,
                BaseSalary = baseSalary,
                HourlyRate = hourlyRate,
                Position = position,
                HireDate = hireDate ?? new DateOnly(2024, 1, 15),
                Nationality = nationality,
                ManagerId = managerId,
                DepartmentId = departmentId,
                DefaultShiftId = defaultShiftId
            };
        }

        private static Expression<Func<EmployeeEntity, bool>> CaptureFilter(
            Mock<IUnitOfWork> unitOfWorkMock,
            out Func<Expression<Func<EmployeeEntity, bool>>?> getCaptured)
        {
            Expression<Func<EmployeeEntity, bool>>? captured = null;

            unitOfWorkMock
                .Setup(u => u._EmployeeRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()))
                .Callback<
                    int,
                    int,
                    Expression<Func<EmployeeEntity, bool>>?,
                    string?,
                    bool,
                    bool,
                    CancellationToken,
                    Expression<Func<EmployeeEntity, object>>[]>((_, _, filter, _, _, _, _, _) => captured = filter)
                .ReturnsAsync((new List<EmployeeEntity>(), 0));

            getCaptured = () => captured;
            return _ => true;
        }

        #region Query Handler Tests

        [Fact]
        public async Task Handle_WhenEmployeesExist_ShouldReturnPagedResultAndForwardQueryParameters()
        {
            var employees = new List<EmployeeEntity>
            {
                CreateEmployee(1, firstName: "Ahmed"),
                CreateEmployee(2, firstName: "Sara"),
                CreateEmployee(3, firstName: "Omar")
            };
            var scenario = CreateHandlerScenario(employees, totalCount: 12);
            using var cts = new CancellationTokenSource();

            var request = CreateRequest(
                pageNumber: 2,
                pageSize: 5,
                sortBy: "FirstName",
                isDescending: true);

            var result = await scenario.Handler.Handle(request, cts.Token);

            Assert.True(result.Success);
            Assert.Equal("Employees retrieved successfully", result.Message);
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
                u => u._EmployeeRepository.GetPagedAsync(
                    2,
                    5,
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>?>(),
                    "FirstName",
                    true,
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenEmployeesExist_ShouldMapAllEmployeePropertiesAccurately()
        {
            var probationDate = new DateTime(2024, 4, 15);
            var employees = new List<EmployeeEntity>
            {
                CreateEmployee(
                    id: 1,
                    firstName: "Ali",
                    lastName: "Hassan",
                    dateOfBirth: new DateOnly(1992, 3, 20),
                    gender: Gender.Male,
                    phoneNumber: "01099887766",
                    nationalId: "29203201234567",
                    employmentType: EmploymentType.FullTime,
                    employmentStatus: EmploymentStatus.Active,
                    probationEndDate: probationDate,
                    baseSalary: 15000m,
                    hourlyRate: 85.23m,
                    position: "Senior Developer",
                    hireDate: new DateOnly(2024, 1, 15),
                    nationality: "Egyptian",
                    managerId: 2,
                    departmentId: 5,
                    defaultShiftId: 1),
                CreateEmployee(
                    id: 2,
                    firstName: "Mona",
                    lastName: "Saeed",
                    gender: Gender.Female,
                    employmentType: EmploymentType.PartTime,
                    employmentStatus: EmploymentStatus.OnLeave,
                    probationEndDate: null,
                    baseSalary: null,
                    hourlyRate: 100m,
                    position: "Consultant",
                    managerId: null,
                    departmentId: 3,
                    defaultShiftId: 2)
            };
            var scenario = CreateHandlerScenario(employees, totalCount: 2);

            var result = await scenario.Handler.Handle(new GetAllEmployeesQuery(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.NotNull(result.Data);
            Assert.Equal(2, result.Data.Items.Count);

            var first = result.Data.Items[0];
            Assert.Equal(1, first.Id);
            Assert.Equal("Ali", first.FirstName);
            Assert.Equal("Hassan", first.LastName);
            Assert.Equal(new DateOnly(1992, 3, 20), first.DateOfBirth);
            Assert.Equal(Gender.Male, first.Gender);
            Assert.Equal("01099887766", first.PhoneNumber);
            Assert.Equal("29203201234567", first.NationalId);
            Assert.Equal(EmploymentType.FullTime, first.EmploymentType);
            Assert.Equal(EmploymentStatus.Active, first.EmploymentStatus);
            Assert.Equal(probationDate, first.ProbationEndDate);
            Assert.Equal(15000m, first.BaseSalary);
            Assert.Equal(85.23m, first.HourlyRate);
            Assert.Equal("Senior Developer", first.Position);
            Assert.Equal(new DateOnly(2024, 1, 15), first.HireDate);
            Assert.Equal("Egyptian", first.Nationality);
            Assert.Equal(2, first.ManagerId);
            Assert.Equal(5, first.DepartmentId);
            Assert.Equal(1, first.DefaultShiftId);

            var second = result.Data.Items[1];
            Assert.Equal(2, second.Id);
            Assert.Null(second.ProbationEndDate);
            Assert.Null(second.BaseSalary);
            Assert.Equal(100m, second.HourlyRate);
            Assert.Null(second.ManagerId);
        }

        [Fact]
        public async Task Handle_WhenNoEmployeesMatch_ShouldReturnSuccessWithEmptyPagedResult()
        {
            var scenario = CreateHandlerScenario(new List<EmployeeEntity>(), totalCount: 0);

            var result = await scenario.Handler.Handle(
                CreateRequest(pageNumber: 1, pageSize: 10),
                CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Employees retrieved successfully", result.Message);
            Assert.NotNull(result.Data);
            Assert.Empty(result.Data.Items);
            Assert.Equal(0, result.Data.TotalCount);
            Assert.Equal(0, result.Data.TotalPages);
            Assert.False(result.Data.HasPreviousPage);
            Assert.False(result.Data.HasNextPage);
        }

        [Fact]
        public async Task Handle_WhenNoFiltersProvided_FilterPredicateShouldMatchAllEmployees()
        {
            var scenario = CreateHandlerScenario();
            CaptureFilter(scenario.UnitOfWorkMock, out var getCaptured);

            await scenario.Handler.Handle(
                CreateRequest(searchTerm: "   ", departmentId: null, employmentStatus: null, employmentType: null),
                CancellationToken.None);

            var capturedFilter = getCaptured();
            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateEmployee(1, firstName: "Ali", departmentId: 1, employmentStatus: EmploymentStatus.Active, employmentType: EmploymentType.FullTime)));
            Assert.True(predicate(CreateEmployee(2, firstName: "Sara", departmentId: 9, employmentStatus: EmploymentStatus.Terminated, employmentType: EmploymentType.Contract)));
        }

        [Fact]
        public async Task Handle_WhenSearchTermProvided_FilterPredicateShouldTrimAndMatchFirstNameLastNameOrPosition()
        {
            var scenario = CreateHandlerScenario();
            CaptureFilter(scenario.UnitOfWorkMock, out var getCaptured);

            await scenario.Handler.Handle(
                CreateRequest(searchTerm: "  Dev  "),
                CancellationToken.None);

            var capturedFilter = getCaptured();
            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateEmployee(1, firstName: "Devon", lastName: "Smith", position: "HR Specialist")));
            Assert.True(predicate(CreateEmployee(2, firstName: "John", lastName: "Devlin", position: "Accountant")));
            Assert.True(predicate(CreateEmployee(3, firstName: "Ali", lastName: "Hassan", position: "Backend Developer")));
            Assert.False(predicate(CreateEmployee(4, firstName: "Sara", lastName: "Nour", position: "HR Manager")));
        }

        [Fact]
        public async Task Handle_WhenDepartmentIdProvided_FilterPredicateShouldMatchOnlyDepartmentEmployees()
        {
            var scenario = CreateHandlerScenario();
            CaptureFilter(scenario.UnitOfWorkMock, out var getCaptured);

            await scenario.Handler.Handle(
                CreateRequest(departmentId: 5),
                CancellationToken.None);

            var capturedFilter = getCaptured();
            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateEmployee(1, departmentId: 5)));
            Assert.False(predicate(CreateEmployee(2, departmentId: 6)));
        }

        [Fact]
        public async Task Handle_WhenEmploymentStatusAndTypeProvided_FilterPredicateShouldMatchBoth()
        {
            var scenario = CreateHandlerScenario();
            CaptureFilter(scenario.UnitOfWorkMock, out var getCaptured);

            await scenario.Handler.Handle(
                CreateRequest(
                    employmentStatus: EmploymentStatus.Active,
                    employmentType: EmploymentType.FullTime),
                CancellationToken.None);

            var capturedFilter = getCaptured();
            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateEmployee(1, employmentStatus: EmploymentStatus.Active, employmentType: EmploymentType.FullTime)));
            Assert.False(predicate(CreateEmployee(2, employmentStatus: EmploymentStatus.Terminated, employmentType: EmploymentType.FullTime)));
            Assert.False(predicate(CreateEmployee(3, employmentStatus: EmploymentStatus.Active, employmentType: EmploymentType.PartTime)));
        }

        [Fact]
        public async Task Handle_WhenAllFiltersProvided_FilterPredicateShouldRequireAllConditions()
        {
            var scenario = CreateHandlerScenario();
            CaptureFilter(scenario.UnitOfWorkMock, out var getCaptured);

            await scenario.Handler.Handle(
                CreateRequest(
                    searchTerm: "Ali",
                    departmentId: 5,
                    employmentStatus: EmploymentStatus.Active,
                    employmentType: EmploymentType.FullTime),
                CancellationToken.None);

            var capturedFilter = getCaptured();
            Assert.NotNull(capturedFilter);
            var predicate = capturedFilter!.Compile();

            Assert.True(predicate(CreateEmployee(1, firstName: "Ali", departmentId: 5, employmentStatus: EmploymentStatus.Active, employmentType: EmploymentType.FullTime)));
            Assert.False(predicate(CreateEmployee(2, firstName: "Omar", departmentId: 5, employmentStatus: EmploymentStatus.Active, employmentType: EmploymentType.FullTime)));
            Assert.False(predicate(CreateEmployee(3, firstName: "Ali", departmentId: 6, employmentStatus: EmploymentStatus.Active, employmentType: EmploymentType.FullTime)));
            Assert.False(predicate(CreateEmployee(4, firstName: "Ali", departmentId: 5, employmentStatus: EmploymentStatus.OnLeave, employmentType: EmploymentType.FullTime)));
            Assert.False(predicate(CreateEmployee(5, firstName: "Ali", departmentId: 5, employmentStatus: EmploymentStatus.Active, employmentType: EmploymentType.Contract)));
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToRepository()
        {
            var scenario = CreateHandlerScenario();
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(new GetAllEmployeesQuery(), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    cts.Token,
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario();

            scenario.UnitOfWorkMock
                .Setup(u => u._EmployeeRepository.GetPagedAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()))
                .ThrowsAsync(new InvalidOperationException("Database connection failed"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new GetAllEmployeesQuery(), CancellationToken.None));

            Assert.Equal("Database connection failed", exception.Message);
        }

        #endregion

        #region Validator Tests

        [Fact]
        public void Validate_WhenQueryUsesDefaults_ShouldPassValidation()
        {
            var validator = new GetAllEmployeesQueryValidator();
            var query = new GetAllEmployeesQuery();

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(100)]
        public void Validate_WhenPageSizeAtBoundaries_ShouldPassValidation(int validPageSize)
        {
            var validator = new GetAllEmployeesQueryValidator();
            var query = CreateRequest(pageSize: validPageSize);

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData("Id")]
        [InlineData("FirstName")]
        [InlineData("LastName")]
        [InlineData("HireDate")]
        [InlineData("Position")]
        [InlineData("DepartmentId")]
        [InlineData("BaseSalary")]
        [InlineData("firstname")]
        [InlineData("basesalary")]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_WhenSortByIsAllowedColumnCaseInsensitive_ShouldPassValidation(string? validSortBy)
        {
            var validator = new GetAllEmployeesQueryValidator();
            var query = CreateRequest(sortBy: validSortBy);

            var result = validator.Validate(query);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Validate_WhenOptionalFiltersAreValid_ShouldPassValidation()
        {
            var validator = new GetAllEmployeesQueryValidator();
            var query = CreateRequest(
                departmentId: 1,
                employmentStatus: EmploymentStatus.Active,
                employmentType: EmploymentType.FullTime);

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
            var validator = new GetAllEmployeesQueryValidator();
            var query = CreateRequest(pageNumber: invalidPageNumber);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllEmployeesQuery.PageNumber)
                    && e.ErrorMessage == "Page number must be at least 1.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(101)]
        [InlineData(500)]
        public void Validate_WhenPageSizeIsOutOfRange_ShouldFailValidation(int invalidPageSize)
        {
            var validator = new GetAllEmployeesQueryValidator();
            var query = CreateRequest(pageSize: invalidPageSize);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllEmployeesQuery.PageSize)
                    && e.ErrorMessage == "Page size must be between 1 and 100.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-50)]
        public void Validate_WhenDepartmentIdIsZeroOrNegative_ShouldFailValidation(int invalidDepartmentId)
        {
            var validator = new GetAllEmployeesQueryValidator();
            var query = CreateRequest(departmentId: invalidDepartmentId);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllEmployeesQuery.DepartmentId)
                    && e.ErrorMessage == "Department ID must be greater than 0.");
        }

        [Theory]
        [InlineData((EmploymentStatus)0)]
        [InlineData((EmploymentStatus)99)]
        public void Validate_WhenEmploymentStatusIsInvalidEnum_ShouldFailValidation(EmploymentStatus invalidStatus)
        {
            var validator = new GetAllEmployeesQueryValidator();
            var query = CreateRequest(employmentStatus: invalidStatus);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllEmployeesQuery.EmploymentStatus)
                    && e.ErrorMessage == "Invalid employment status.");
        }

        [Theory]
        [InlineData((EmploymentType)0)]
        [InlineData((EmploymentType)99)]
        public void Validate_WhenEmploymentTypeIsInvalidEnum_ShouldFailValidation(EmploymentType invalidType)
        {
            var validator = new GetAllEmployeesQueryValidator();
            var query = CreateRequest(employmentType: invalidType);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllEmployeesQuery.EmploymentType)
                    && e.ErrorMessage == "Invalid employment type.");
        }

        [Theory]
        [InlineData("InvalidColumn")]
        [InlineData("NationalId")]
        [InlineData("Id DESC")]
        public void Validate_WhenSortByIsNotInAllowedColumns_ShouldFailValidation(string invalidSortBy)
        {
            var validator = new GetAllEmployeesQueryValidator();
            var query = CreateRequest(sortBy: invalidSortBy);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetAllEmployeesQuery.SortBy)
                    && e.ErrorMessage == "SortBy must be one of: Id, FirstName, LastName, HireDate, Position, DepartmentId, BaseSalary.");
        }

        [Fact]
        public void Validate_WhenMultipleFieldsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new GetAllEmployeesQueryValidator();
            var query = CreateRequest(
                pageNumber: 0,
                pageSize: 101,
                departmentId: 0,
                employmentStatus: (EmploymentStatus)99,
                employmentType: (EmploymentType)99,
                sortBy: "Invalid");

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllEmployeesQuery.PageNumber));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllEmployeesQuery.PageSize));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllEmployeesQuery.DepartmentId));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllEmployeesQuery.EmploymentStatus));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllEmployeesQuery.EmploymentType));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetAllEmployeesQuery.SortBy));
        }

        #endregion
    }
}
