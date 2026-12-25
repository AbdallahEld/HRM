using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Employee.Queries.GetEmployeeById;
using HR.Domain.Data.Entities.Enums;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using EmployeeEntity = HR.Domain.Data.Entities.Employee;

namespace HR.Tests.Features.Employee
{
    public class GetEmployeeByIdTests
    {
        private static (
            GetEmployeeByIdQueryHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(EmployeeEntity? employee = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._EmployeeRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()))
                .ReturnsAsync(employee);

            var handler = new GetEmployeeByIdQueryHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static EmployeeEntity CreateEmployee(
            int id,
            string firstName = "Ali",
            string lastName = "Hassan",
            DateOnly? dateOfBirth = null,
            Gender gender = Gender.Male,
            string phoneNumber = "01099887766",
            string nationalId = "29203201234567",
            EmploymentType employmentType = EmploymentType.FullTime,
            EmploymentStatus employmentStatus = EmploymentStatus.Active,
            DateTime? probationEndDate = null,
            decimal? baseSalary = 15000m,
            decimal? hourlyRate = 85.23m,
            string position = "Senior Developer",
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
                DateOfBirth = dateOfBirth ?? new DateOnly(1992, 3, 20),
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

        #region Query Tests

        [Fact]
        public void Constructor_ShouldInitializeIdProperty()
        {
            var query = new GetEmployeeByIdQuery(5);

            Assert.Equal(5, query.Id);
        }

        #endregion

        #region Query Handler Tests

        [Fact]
        public async Task Handle_WhenEmployeeExistsWithAllFields_ShouldReturnSuccessAndMappedDto()
        {
            var probationDate = new DateTime(2024, 4, 15);
            var employee = CreateEmployee(
                id: 5,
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
                defaultShiftId: 1);
            var scenario = CreateHandlerScenario(employee);
            using var cts = new CancellationTokenSource();

            var result = await scenario.Handler.Handle(new GetEmployeeByIdQuery(5), cts.Token);

            Assert.True(result.Success);
            Assert.Equal("Employee retrieved successfully", result.Message);
            Assert.Null(result.Errors);
            Assert.NotNull(result.Data);
            Assert.Equal(5, result.Data.Id);
            Assert.Equal("Ali", result.Data.FirstName);
            Assert.Equal("Hassan", result.Data.LastName);
            Assert.Equal(new DateOnly(1992, 3, 20), result.Data.DateOfBirth);
            Assert.Equal(Gender.Male, result.Data.Gender);
            Assert.Equal("01099887766", result.Data.PhoneNumber);
            Assert.Equal("29203201234567", result.Data.NationalId);
            Assert.Equal(EmploymentType.FullTime, result.Data.EmploymentType);
            Assert.Equal(EmploymentStatus.Active, result.Data.EmploymentStatus);
            Assert.Equal(probationDate, result.Data.ProbationEndDate);
            Assert.Equal(15000m, result.Data.BaseSalary);
            Assert.Equal(85.23m, result.Data.HourlyRate);
            Assert.Equal("Senior Developer", result.Data.Position);
            Assert.Equal(new DateOnly(2024, 1, 15), result.Data.HireDate);
            Assert.Equal("Egyptian", result.Data.Nationality);
            Assert.Equal(2, result.Data.ManagerId);
            Assert.Equal(5, result.Data.DepartmentId);
            Assert.Equal(1, result.Data.DefaultShiftId);

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenEmployeeExistsWithNullOptionalFields_ShouldMapNullFieldsAccurately()
        {
            var employee = CreateEmployee(
                id: 2,
                probationEndDate: null,
                baseSalary: null,
                hourlyRate: 100m,
                managerId: null);
            var scenario = CreateHandlerScenario(employee);

            var result = await scenario.Handler.Handle(new GetEmployeeByIdQuery(2), CancellationToken.None);

            Assert.True(result.Success);
            Assert.NotNull(result.Data);
            Assert.Equal(2, result.Data.Id);
            Assert.Null(result.Data.ProbationEndDate);
            Assert.Null(result.Data.BaseSalary);
            Assert.Equal(100m, result.Data.HourlyRate);
            Assert.Null(result.Data.ManagerId);
        }

        [Fact]
        public async Task Handle_ShouldQueryEmployeeByRequestedIdWithNoTracking()
        {
            Expression<Func<EmployeeEntity, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var employee = CreateEmployee(id: 5);
            var scenario = CreateHandlerScenario(employee);

            scenario.UnitOfWorkMock
                .Setup(u => u._EmployeeRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()))
                .Callback<
                    Expression<Func<EmployeeEntity, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<EmployeeEntity, object>>[]>((filter, trackChanges, _, _) =>
                {
                    capturedFilter = filter;
                    capturedTrackChanges = trackChanges;
                })
                .ReturnsAsync(employee);

            await scenario.Handler.Handle(new GetEmployeeByIdQuery(5), CancellationToken.None);

            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(CreateEmployee(5)));
            Assert.False(predicate(CreateEmployee(6)));
            Assert.False(predicate(CreateEmployee(0)));
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToRepository()
        {
            var scenario = CreateHandlerScenario(CreateEmployee(id: 5));
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(new GetEmployeeByIdQuery(5), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenEmployeeDoesNotExist_ShouldThrowNotFoundException()
        {
            var scenario = CreateHandlerScenario(employee: null);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(new GetEmployeeByIdQuery(999), CancellationToken.None));

            Assert.Equal("Employee with Id = 999 was not found.", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    false,
                    CancellationToken.None,
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario();

            scenario.UnitOfWorkMock
                .Setup(u => u._EmployeeRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()))
                .ThrowsAsync(new InvalidOperationException("Database connection failed"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new GetEmployeeByIdQuery(5), CancellationToken.None));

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
            var validator = new GetEmployeeByIdQueryValidator();
            var query = new GetEmployeeByIdQuery(validId);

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
            var validator = new GetEmployeeByIdQueryValidator();
            var query = new GetEmployeeByIdQuery(invalidId);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetEmployeeByIdQuery.Id)
                    && e.ErrorMessage == "Employee ID must be greater than 0.");
        }

        #endregion
    }
}
