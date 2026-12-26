using HR.Application.Features.LeaveTypes.Commands.CreateLeaveType;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;

namespace HR.Tests.Features.LeaveTypes
{
    public class CreateLeaveTypeTests
    {
        private static (
            CreateLeaveTypeCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(LeaveType? existingLeaveType = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.GetAsync(
                    It.IsAny<Expression<Func<LeaveType, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()))
                .ReturnsAsync(existingLeaveType);

            unitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.AddAsync(It.IsAny<LeaveType>()))
                .Returns(Task.CompletedTask);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            var handler = new CreateLeaveTypeCommandHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static CreateLeaveTypeCommand CreateRequest(
            string name = "Annual Leave",
            int maxDaysPerYear = 21,
            bool isPaid = true,
            bool carryOverAllowed = true,
            bool requiresApproval = true)
        {
            return new CreateLeaveTypeCommand
            {
                Name = name,
                MaxDaysPerYear = maxDaysPerYear,
                IsPaid = isPaid,
                CarryOverAllowed = carryOverAllowed,
                RequiresApproval = requiresApproval
            };
        }

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenLeaveTypeNameAlreadyExists_ShouldReturnFailureAndNotPersist()
        {
            var existing = new LeaveType { Id = 1, Name = "Annual Leave" };
            var scenario = CreateHandlerScenario(existingLeaveType: existing);
            using var cts = new CancellationTokenSource();

            var result = await scenario.Handler.Handle(
                CreateRequest(name: "  Annual Leave  "),
                cts.Token);

            Assert.False(result.Success);
            Assert.Equal("Create failed", result.Message);
            Assert.Contains("Leave type 'Annual Leave' already exists.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.AddAsync(It.IsAny<LeaveType>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_ShouldCheckDuplicateNameCaseInsensitivelyAfterTrimmingWithNoTracking()
        {
            Expression<Func<LeaveType, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var scenario = CreateHandlerScenario(existingLeaveType: null);
            using var cts = new CancellationTokenSource();

            scenario.UnitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.GetAsync(
                    It.IsAny<Expression<Func<LeaveType, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()))
                .Callback<
                    Expression<Func<LeaveType, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<LeaveType, object>>[]>((filter, trackChanges, _, _) =>
                {
                    capturedFilter = filter;
                    capturedTrackChanges = trackChanges;
                })
                .ReturnsAsync((LeaveType?)null);

            await scenario.Handler.Handle(CreateRequest(name: "  annual leave  "), cts.Token);

            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.GetAsync(
                    It.IsAny<Expression<Func<LeaveType, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(cts.Token),
                Times.Once());

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(new LeaveType { Name = "Annual Leave" }));
            Assert.True(predicate(new LeaveType { Name = "ANNUAL LEAVE" }));
            Assert.True(predicate(new LeaveType { Name = "annual leave" }));
            Assert.False(predicate(new LeaveType { Name = "Sick Leave" }));
        }

        [Fact]
        public async Task Handle_WhenCommandIsValid_ShouldTrimNameCreateLeaveTypeAndReturnSuccess()
        {
            var scenario = CreateHandlerScenario(existingLeaveType: null);
            LeaveType? capturedLeaveType = null;
            using var cts = new CancellationTokenSource();

            scenario.UnitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.AddAsync(It.IsAny<LeaveType>()))
                .Callback<LeaveType>(lt => capturedLeaveType = lt)
                .Returns(Task.CompletedTask);

            var request = CreateRequest(
                name: "  Annual Leave  ",
                maxDaysPerYear: 21,
                isPaid: true,
                carryOverAllowed: true,
                requiresApproval: true);

            var result = await scenario.Handler.Handle(request, cts.Token);

            Assert.True(result.Success);
            Assert.Equal("Leave type created successfully", result.Message);
            Assert.Null(result.Errors);
            Assert.NotNull(capturedLeaveType);
            Assert.Equal(capturedLeaveType!.Id, result.Data);
            Assert.Equal("Annual Leave", capturedLeaveType.Name);
            Assert.Equal(21, capturedLeaveType.MaxDaysPerYear);
            Assert.True(capturedLeaveType.IsPaid);
            Assert.True(capturedLeaveType.CarryOverAllowed);
            Assert.True(capturedLeaveType.RequiresApproval);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.AddAsync(It.IsAny<LeaveType>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(cts.Token),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenBooleanFlagsAreFalse_ShouldPersistFalseFlagsAccurately()
        {
            var scenario = CreateHandlerScenario(existingLeaveType: null);
            LeaveType? capturedLeaveType = null;

            scenario.UnitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.AddAsync(It.IsAny<LeaveType>()))
                .Callback<LeaveType>(lt => capturedLeaveType = lt)
                .Returns(Task.CompletedTask);

            var request = CreateRequest(
                name: "Unpaid Leave",
                maxDaysPerYear: 10,
                isPaid: false,
                carryOverAllowed: false,
                requiresApproval: false);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.NotNull(capturedLeaveType);
            Assert.False(capturedLeaveType!.IsPaid);
            Assert.False(capturedLeaveType.CarryOverAllowed);
            Assert.False(capturedLeaveType.RequiresApproval);
        }

        [Fact]
        public async Task Handle_WhenSaveChangesThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario(existingLeaveType: null);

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
        public void Validate_WhenCommandIsValid_ShouldPassValidation()
        {
            var validator = new CreateLeaveTypeCommandValidator();
            var command = CreateRequest();

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(50, 1)]
        [InlineData(50, 365)]
        public void Validate_WhenNameAndMaxDaysAreAtBoundaries_ShouldPassValidation(
            int nameLength,
            int maxDaysPerYear)
        {
            var validator = new CreateLeaveTypeCommandValidator();
            var command = CreateRequest(
                name: new string('A', nameLength),
                maxDaysPerYear: maxDaysPerYear);

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_WhenNameIsNullOrEmptyOrWhitespace_ShouldFailValidation(string? invalidName)
        {
            var validator = new CreateLeaveTypeCommandValidator();
            var command = CreateRequest(name: invalidName!);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateLeaveTypeCommand.Name)
                    && e.ErrorMessage == "Name is required.");
        }

        [Fact]
        public void Validate_WhenNameExceeds50Characters_ShouldFailValidation()
        {
            var validator = new CreateLeaveTypeCommandValidator();
            var command = CreateRequest(name: new string('A', 51));

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateLeaveTypeCommand.Name)
                    && e.ErrorMessage == "Name cannot exceed 50 characters.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-10)]
        [InlineData(366)]
        [InlineData(1000)]
        public void Validate_WhenMaxDaysPerYearIsOutOfRange_ShouldFailValidation(int invalidMaxDays)
        {
            var validator = new CreateLeaveTypeCommandValidator();
            var command = CreateRequest(maxDaysPerYear: invalidMaxDays);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateLeaveTypeCommand.MaxDaysPerYear)
                    && e.ErrorMessage == "Max days per year must be between 1 and 365.");
        }

        [Fact]
        public void Validate_WhenMultipleFieldsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new CreateLeaveTypeCommandValidator();
            var command = CreateRequest(name: "", maxDaysPerYear: 0);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateLeaveTypeCommand.Name));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateLeaveTypeCommand.MaxDaysPerYear));
        }

        #endregion
    }
}
