using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.LeaveTypes.Commands.DeleteLeaveType;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;

namespace HR.Tests.Features.LeaveTypes
{
    public class DeleteLeaveTypeTests
    {
        private const int LeaveTypeId = 5;

        private static (
            DeleteLeaveTypeCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(
            LeaveType? existingLeaveType,
            Leave? existingLeave = null,
            EmployeeLeaveBalance? existingBalance = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(existingLeaveType);

            unitOfWorkMock
                .Setup(u => u._LeaveRepository.GetAsync(
                    It.IsAny<Expression<Func<Leave, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<Leave, object>>[]>()))
                .ReturnsAsync(existingLeave);

            unitOfWorkMock
                .Setup(u => u._EmployeeLeaveBalanceRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeLeaveBalance, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeLeaveBalance, object>>[]>()))
                .ReturnsAsync(existingBalance);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            var handler = new DeleteLeaveTypeCommandHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static LeaveType CreateLeaveType(
            int id = LeaveTypeId,
            string name = "Annual Leave")
        {
            return new LeaveType
            {
                Id = id,
                Name = name
            };
        }

        #region Command Tests

        [Fact]
        public void Constructor_ShouldInitializeIdProperty()
        {
            var command = new DeleteLeaveTypeCommand(LeaveTypeId);

            Assert.Equal(LeaveTypeId, command.Id);
        }

        #endregion

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenLeaveTypeNotFound_ShouldThrowNotFoundExceptionAndNotDelete()
        {
            var scenario = CreateHandlerScenario(existingLeaveType: null);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(new DeleteLeaveTypeCommand(999), CancellationToken.None));

            Assert.Equal("LeaveType with Id = 999 was not found.", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveRepository.GetAsync(
                    It.IsAny<Expression<Func<Leave, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<Leave, object>>[]>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeLeaveBalanceRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeLeaveBalance, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeLeaveBalance, object>>[]>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.DeleteAsync(It.IsAny<LeaveType>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenReferencedByExistingLeaveRequests_ShouldReturnFailureAndNotDelete()
        {
            Expression<Func<Leave, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var existing = CreateLeaveType(id: LeaveTypeId, name: "Annual Leave");
            var existingLeave = new Leave { Id = 10, LeaveTypeId = LeaveTypeId };
            var scenario = CreateHandlerScenario(existingLeaveType: existing, existingLeave: existingLeave);

            scenario.UnitOfWorkMock
                .Setup(u => u._LeaveRepository.GetAsync(
                    It.IsAny<Expression<Func<Leave, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<Leave, object>>[]>()))
                .Callback<
                    Expression<Func<Leave, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<Leave, object>>[]>((filter, trackChanges, _, _) =>
                {
                    capturedFilter = filter;
                    capturedTrackChanges = trackChanges;
                })
                .ReturnsAsync(existingLeave);

            var result = await scenario.Handler.Handle(new DeleteLeaveTypeCommand(LeaveTypeId), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Delete operation failed", result.Message);
            Assert.Contains(
                "Cannot delete leave type because it is referenced by existing leave requests.",
                result.Errors);
            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(new Leave { LeaveTypeId = LeaveTypeId }));
            Assert.False(predicate(new Leave { LeaveTypeId = LeaveTypeId + 1 }));

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeLeaveBalanceRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeLeaveBalance, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeLeaveBalance, object>>[]>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.DeleteAsync(It.IsAny<LeaveType>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenReferencedByExistingLeaveBalances_ShouldReturnFailureAndNotDelete()
        {
            Expression<Func<EmployeeLeaveBalance, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var existing = CreateLeaveType(id: LeaveTypeId, name: "Annual Leave");
            var existingBalance = new EmployeeLeaveBalance { Id = 20, LeaveTypeId = LeaveTypeId };
            var scenario = CreateHandlerScenario(
                existingLeaveType: existing,
                existingLeave: null,
                existingBalance: existingBalance);

            scenario.UnitOfWorkMock
                .Setup(u => u._EmployeeLeaveBalanceRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeLeaveBalance, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeLeaveBalance, object>>[]>()))
                .Callback<
                    Expression<Func<EmployeeLeaveBalance, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<EmployeeLeaveBalance, object>>[]>((filter, trackChanges, _, _) =>
                {
                    capturedFilter = filter;
                    capturedTrackChanges = trackChanges;
                })
                .ReturnsAsync(existingBalance);

            var result = await scenario.Handler.Handle(new DeleteLeaveTypeCommand(LeaveTypeId), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Delete operation failed", result.Message);
            Assert.Contains(
                "Cannot delete leave type because it is referenced by existing leave balances.",
                result.Errors);
            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(new EmployeeLeaveBalance { LeaveTypeId = LeaveTypeId }));
            Assert.False(predicate(new EmployeeLeaveBalance { LeaveTypeId = LeaveTypeId + 1 }));

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.DeleteAsync(It.IsAny<LeaveType>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenLeaveTypeExistsAndIsUnreferenced_ShouldDeleteAndReturnSuccess()
        {
            var existing = CreateLeaveType(id: LeaveTypeId, name: "Annual Leave");
            var scenario = CreateHandlerScenario(existingLeaveType: existing);

            var result = await scenario.Handler.Handle(new DeleteLeaveTypeCommand(LeaveTypeId), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(LeaveTypeId, result.Data);
            Assert.Equal("Leave type deleted successfully", result.Message);
            Assert.Null(result.Errors);

            scenario.UnitOfWorkMock.Verify(u => u._LeaveTypeRepository.DeleteAsync(existing), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once());
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToAllAsyncCalls()
        {
            var existing = CreateLeaveType(id: LeaveTypeId, name: "Annual Leave");
            var scenario = CreateHandlerScenario(existingLeaveType: existing);
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(new DeleteLeaveTypeCommand(LeaveTypeId), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.GetByIdAsync(LeaveTypeId, cts.Token),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveRepository.GetAsync(
                    It.IsAny<Expression<Func<Leave, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<Leave, object>>[]>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeLeaveBalanceRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeLeaveBalance, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<EmployeeLeaveBalance, object>>[]>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(cts.Token),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenSaveChangesThrowsException_ShouldPropagateException()
        {
            var existing = CreateLeaveType(id: LeaveTypeId);
            var scenario = CreateHandlerScenario(existingLeaveType: existing);

            scenario.UnitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Database failure"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new DeleteLeaveTypeCommand(LeaveTypeId), CancellationToken.None));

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
            var validator = new DeleteLeaveTypeCommandValidator();
            var command = new DeleteLeaveTypeCommand(validId);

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
            var validator = new DeleteLeaveTypeCommandValidator();
            var command = new DeleteLeaveTypeCommand(invalidId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(DeleteLeaveTypeCommand.Id)
                    && e.ErrorMessage == "Leave type ID must be greater than 0.");
        }

        #endregion
    }
}
