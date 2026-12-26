using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.LeaveTypes.Commands.UpdateLeaveType;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;

namespace HR.Tests.Features.LeaveTypes
{
    public class UpdateLeaveTypeTests
    {
        private const int LeaveTypeId = 5;

        private static (
            UpdateLeaveTypeCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(
            LeaveType? existingLeaveType,
            LeaveType? duplicateLeaveType = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(existingLeaveType);

            unitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.GetAsync(
                    It.IsAny<Expression<Func<LeaveType, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()))
                .ReturnsAsync(duplicateLeaveType);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            var handler = new UpdateLeaveTypeCommandHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static UpdateLeaveTypeCommand CreateRequest(
            int id = LeaveTypeId,
            string name = "Annual Leave",
            int maxDaysPerYear = 21,
            bool isPaid = true,
            bool carryOverAllowed = true,
            bool requiresApproval = true)
        {
            return new UpdateLeaveTypeCommand
            {
                Id = id,
                Name = name,
                MaxDaysPerYear = maxDaysPerYear,
                IsPaid = isPaid,
                CarryOverAllowed = carryOverAllowed,
                RequiresApproval = requiresApproval
            };
        }

        private static LeaveType CreateLeaveType(
            int id = LeaveTypeId,
            string name = "Old Name",
            int maxDaysPerYear = 10,
            bool isPaid = false,
            bool carryOverAllowed = false,
            bool requiresApproval = false)
        {
            return new LeaveType
            {
                Id = id,
                Name = name,
                MaxDaysPerYear = maxDaysPerYear,
                IsPaid = isPaid,
                CarryOverAllowed = carryOverAllowed,
                RequiresApproval = requiresApproval
            };
        }

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenLeaveTypeNotFound_ShouldThrowNotFoundExceptionAndNotPersist()
        {
            var scenario = CreateHandlerScenario(existingLeaveType: null);
            using var cts = new CancellationTokenSource();

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(CreateRequest(id: 999), cts.Token));

            Assert.Equal("LeaveType with Id = 999 was not found.", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.GetAsync(
                    It.IsAny<Expression<Func<LeaveType, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.UpdateAsync(It.IsAny<LeaveType>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenDuplicateNameExistsOnAnotherLeaveType_ShouldReturnFailureWithoutMutatingOrPersisting()
        {
            var existing = CreateLeaveType(id: LeaveTypeId, name: "Annual Leave");
            var duplicate = CreateLeaveType(id: 8, name: "Sick Leave");
            var scenario = CreateHandlerScenario(existing, duplicate);
            using var cts = new CancellationTokenSource();

            var result = await scenario.Handler.Handle(
                CreateRequest(id: LeaveTypeId, name: "  Sick Leave  "),
                cts.Token);

            Assert.False(result.Success);
            Assert.Equal("Update failed", result.Message);
            Assert.Contains("Leave type 'Sick Leave' already exists.", result.Errors);
            Assert.Equal("Annual Leave", existing.Name);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.UpdateAsync(It.IsAny<LeaveType>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_ShouldCheckDuplicateNameExcludingSelfCaseInsensitivelyWithNoTracking()
        {
            Expression<Func<LeaveType, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var existing = CreateLeaveType(id: LeaveTypeId, name: "Annual Leave");
            var scenario = CreateHandlerScenario(existing, duplicateLeaveType: null);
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

            await scenario.Handler.Handle(CreateRequest(id: LeaveTypeId, name: "  annual leave  "), cts.Token);

            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.GetByIdAsync(LeaveTypeId, cts.Token),
                Times.Once());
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
            Assert.True(predicate(CreateLeaveType(id: 8, name: "Annual Leave")));
            Assert.True(predicate(CreateLeaveType(id: 8, name: "ANNUAL LEAVE")));
            Assert.False(predicate(CreateLeaveType(id: LeaveTypeId, name: "Annual Leave")));
            Assert.False(predicate(CreateLeaveType(id: 8, name: "Sick Leave")));
        }

        [Fact]
        public async Task Handle_WhenCommandIsValid_ShouldTrimNameUpdateAllPropertiesAndReturnSuccess()
        {
            var existing = CreateLeaveType(
                id: LeaveTypeId,
                name: "Old Name",
                maxDaysPerYear: 10,
                isPaid: false,
                carryOverAllowed: false,
                requiresApproval: false);
            var scenario = CreateHandlerScenario(existing, duplicateLeaveType: null);
            using var cts = new CancellationTokenSource();

            var request = CreateRequest(
                id: LeaveTypeId,
                name: "  Annual Leave  ",
                maxDaysPerYear: 21,
                isPaid: true,
                carryOverAllowed: true,
                requiresApproval: true);

            var result = await scenario.Handler.Handle(request, cts.Token);

            Assert.True(result.Success);
            Assert.Equal(LeaveTypeId, result.Data);
            Assert.Equal("Leave type updated successfully", result.Message);
            Assert.Null(result.Errors);
            Assert.Equal("Annual Leave", existing.Name);
            Assert.Equal(21, existing.MaxDaysPerYear);
            Assert.True(existing.IsPaid);
            Assert.True(existing.CarryOverAllowed);
            Assert.True(existing.RequiresApproval);

            scenario.UnitOfWorkMock.Verify(u => u._LeaveTypeRepository.UpdateAsync(existing), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(cts.Token), Times.Once());
        }

        [Fact]
        public async Task Handle_WhenBooleanFlagsAreToggledToFalse_ShouldUpdateFlagsAccurately()
        {
            var existing = CreateLeaveType(
                id: LeaveTypeId,
                isPaid: true,
                carryOverAllowed: true,
                requiresApproval: true);
            var scenario = CreateHandlerScenario(existing, duplicateLeaveType: null);

            var request = CreateRequest(
                id: LeaveTypeId,
                name: "Unpaid Leave",
                maxDaysPerYear: 10,
                isPaid: false,
                carryOverAllowed: false,
                requiresApproval: false);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.False(existing.IsPaid);
            Assert.False(existing.CarryOverAllowed);
            Assert.False(existing.RequiresApproval);
        }

        [Fact]
        public async Task Handle_WhenSaveChangesThrowsException_ShouldPropagateException()
        {
            var existing = CreateLeaveType(id: LeaveTypeId);
            var scenario = CreateHandlerScenario(existing, duplicateLeaveType: null);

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
            var validator = new UpdateLeaveTypeCommandValidator();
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
            var validator = new UpdateLeaveTypeCommandValidator();
            var command = CreateRequest(
                name: new string('A', nameLength),
                maxDaysPerYear: maxDaysPerYear);

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public void Validate_WhenIdIsZeroOrNegative_ShouldFailValidation(int invalidId)
        {
            var validator = new UpdateLeaveTypeCommandValidator();
            var command = CreateRequest(id: invalidId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLeaveTypeCommand.Id)
                    && e.ErrorMessage == "Leave type ID must be greater than 0.");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_WhenNameIsNullOrEmptyOrWhitespace_ShouldFailValidation(string? invalidName)
        {
            var validator = new UpdateLeaveTypeCommandValidator();
            var command = CreateRequest(name: invalidName!);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLeaveTypeCommand.Name)
                    && e.ErrorMessage == "Name is required.");
        }

        [Fact]
        public void Validate_WhenNameExceeds50Characters_ShouldFailValidation()
        {
            var validator = new UpdateLeaveTypeCommandValidator();
            var command = CreateRequest(name: new string('A', 51));

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLeaveTypeCommand.Name)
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
            var validator = new UpdateLeaveTypeCommandValidator();
            var command = CreateRequest(maxDaysPerYear: invalidMaxDays);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateLeaveTypeCommand.MaxDaysPerYear)
                    && e.ErrorMessage == "Max days per year must be between 1 and 365.");
        }

        [Fact]
        public void Validate_WhenMultipleFieldsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new UpdateLeaveTypeCommandValidator();
            var command = CreateRequest(id: 0, name: "", maxDaysPerYear: 0);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateLeaveTypeCommand.Id));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateLeaveTypeCommand.Name));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateLeaveTypeCommand.MaxDaysPerYear));
        }

        #endregion
    }
}
