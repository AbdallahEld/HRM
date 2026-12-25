using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.EmployeeLeaveBalance.Handlers;
using HR.Application.Features.Leaves.Commands.ApproveEmployeeLeave;
using HR.Application.Features.Leaves.Services.ValidateActualManager;
using HR.Application.Shared;
using HR.Domain.Data.Entities.Enums;
using HR.Domain.Events.Employee;
using HR.Domain.UnitOfWork;
using MediatR;
using Moq;
using System.Linq.Expressions;
using EmployeeEntity = HR.Domain.Data.Entities.Employee;
using EmployeeLeaveBalanceEntity = HR.Domain.Data.Entities.EmployeeLeaveBalance;
using LeaveEntity = HR.Domain.Data.Entities.Leave;

namespace HR.Tests.Features.Leaves
{
    public class ApproveEmployeeLeaveTests
    {
        private const int LeaveId = 15;
        private const int ManagerId = 7;
        private const int EmployeeId = 20;
        private const int LeaveTypeId = 1;
        private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

        private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => utcNow;
        }

        private static (
            ApproveEmployeeLeaveCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock,
            Mock<IValidateActualManager> ValidateActualManagerMock,
            Mock<IMediator> MediatorMock
        ) CreateHandlerScenario(
            LeaveEntity? leave,
            ApiResponse<string>? managerValidationResult = null,
            DateTimeOffset? utcNow = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var validateActualManagerMock = new Mock<IValidateActualManager>();
            var mediatorMock = new Mock<IMediator>();
            var timeProvider = new FixedTimeProvider(utcNow ?? FixedUtcNow);

            unitOfWorkMock
                .Setup(u => u._LeaveRepository.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(leave);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            unitOfWorkMock
                .Setup(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            unitOfWorkMock
                .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            unitOfWorkMock
                .Setup(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            validateActualManagerMock
                .Setup(v => v.ValidateManager(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(managerValidationResult ?? ApiResponse<string>.SuccessResponse("Manager validation successful."));

            mediatorMock
                .Setup(m => m.Publish(It.IsAny<EmployeeLeaveApproved>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            var handler = new ApproveEmployeeLeaveCommandHandler(
                unitOfWorkMock.Object,
                validateActualManagerMock.Object,
                mediatorMock.Object,
                timeProvider);

            return (handler, unitOfWorkMock, validateActualManagerMock, mediatorMock);
        }

        private static (
            ValidateActualManager Validator,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateManagerValidatorScenario(EmployeeEntity? employee)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._EmployeeRepository.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(employee);

            var validator = new ValidateActualManager(unitOfWorkMock.Object);

            return (validator, unitOfWorkMock);
        }

        private static (
            DeductLeaveBalanceHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateDeductBalanceScenario(EmployeeLeaveBalanceEntity? leaveBalance)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._EmployeeLeaveBalanceRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeLeaveBalanceEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeLeaveBalanceEntity, object>>[]>()))
                .ReturnsAsync(leaveBalance);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            var handler = new DeductLeaveBalanceHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static LeaveEntity CreateLeave(
            int id = LeaveId,
            int employeeId = EmployeeId,
            int leaveTypeId = LeaveTypeId,
            LeaveStatus status = LeaveStatus.Pending,
            int totalDays = 3,
            DateOnly? startDate = null,
            int? approverId = null,
            DateOnly? approvedAt = null)
        {
            var start = startDate ?? new DateOnly(2026, 6, 1);
            return new LeaveEntity
            {
                Id = id,
                EmployeeId = employeeId,
                LeaveTypeId = leaveTypeId,
                Status = status,
                TotalDays = totalDays,
                StartDate = start,
                EndDate = start.AddDays(totalDays - 1),
                Reason = "Annual vacation",
                ApproverId = approverId,
                ApprovedAt = approvedAt
            };
        }

        private static EmployeeEntity CreateEmployee(int id = EmployeeId, int? managerId = ManagerId)
        {
            return new EmployeeEntity
            {
                Id = id,
                FirstName = "Ali",
                LastName = "Hassan",
                ManagerId = managerId
            };
        }

        private static EmployeeLeaveBalanceEntity CreateLeaveBalance(
            int employeeId = EmployeeId,
            int leaveTypeId = LeaveTypeId,
            int year = 2026,
            int totalAllocatedDays = 21,
            int usedDays = 5)
        {
            return new EmployeeLeaveBalanceEntity
            {
                Id = 1,
                EmployeeId = employeeId,
                LeaveTypeId = leaveTypeId,
                Year = year,
                TotalAllocatedDays = totalAllocatedDays,
                UsedDays = usedDays
            };
        }

        #region Command Tests

        [Fact]
        public void Constructor_ShouldInitializeLeaveIdAndManagerId()
        {
            var command = new ApproveEmployeeLeaveCommand(leaveId: 15, managerId: 7);

            Assert.Equal(15, command.LeaveId);
            Assert.Equal(7, command.ManagerId);
        }

        #endregion

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenLeaveNotFound_ShouldThrowNotFoundExceptionWithoutStartingTransaction()
        {
            var scenario = CreateHandlerScenario(leave: null);
            using var cts = new CancellationTokenSource();

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(new ApproveEmployeeLeaveCommand(999, ManagerId), cts.Token));

            Assert.Equal("Leave with Id = 999 was not found.", exception.Message);

            scenario.ValidateActualManagerMock.Verify(
                v => v.ValidateManager(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u._LeaveRepository.UpdateAsync(It.IsAny<LeaveEntity>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.MediatorMock.Verify(
                m => m.Publish(It.IsAny<EmployeeLeaveApproved>(), It.IsAny<CancellationToken>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Theory]
        [InlineData(LeaveStatus.Approved)]
        [InlineData(LeaveStatus.Rejected)]
        public async Task Handle_WhenLeaveIsNotPending_ShouldReturnFailureWithoutStartingTransaction(LeaveStatus nonPendingStatus)
        {
            var leave = CreateLeave(status: nonPendingStatus, approverId: null, approvedAt: null);
            var scenario = CreateHandlerScenario(leave);

            var result = await scenario.Handler.Handle(new ApproveEmployeeLeaveCommand(LeaveId, ManagerId), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("Leave request is not pending and cannot be approved.", result.Errors);
            Assert.Equal(nonPendingStatus, leave.Status);
            Assert.Null(leave.ApproverId);
            Assert.Null(leave.ApprovedAt);

            scenario.ValidateActualManagerMock.Verify(
                v => v.ValidateManager(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u._LeaveRepository.UpdateAsync(It.IsAny<LeaveEntity>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.MediatorMock.Verify(
                m => m.Publish(It.IsAny<EmployeeLeaveApproved>(), It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenManagerValidationFails_ShouldReturnFailureWithoutStartingTransaction()
        {
            var leave = CreateLeave(status: LeaveStatus.Pending);
            var managerFailure = ApiResponse<string>.FailureResponse(
                new List<string> { "You are not authorized to approve this leave request." });
            var scenario = CreateHandlerScenario(leave, managerValidationResult: managerFailure);
            using var cts = new CancellationTokenSource();

            var result = await scenario.Handler.Handle(new ApproveEmployeeLeaveCommand(LeaveId, ManagerId), cts.Token);

            Assert.False(result.Success);
            Assert.Contains("You are not authorized to approve this leave request.", result.Errors);
            Assert.Equal(LeaveStatus.Pending, leave.Status);
            Assert.Null(leave.ApproverId);
            Assert.Null(leave.ApprovedAt);

            scenario.ValidateActualManagerMock.Verify(
                v => v.ValidateManager(ManagerId, EmployeeId, cts.Token),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u._LeaveRepository.UpdateAsync(It.IsAny<LeaveEntity>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.MediatorMock.Verify(
                m => m.Publish(It.IsAny<EmployeeLeaveApproved>(), It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenLeaveIsPendingAndManagerIsValid_ShouldApproveSavePublishAndCommit()
        {
            var leave = CreateLeave(status: LeaveStatus.Pending, totalDays: 3);
            var scenario = CreateHandlerScenario(leave, utcNow: FixedUtcNow);
            using var cts = new CancellationTokenSource();

            var result = await scenario.Handler.Handle(new ApproveEmployeeLeaveCommand(LeaveId, ManagerId), cts.Token);

            Assert.True(result.Success);
            Assert.Equal("Leave request approved successfully.", result.Data);
            Assert.Equal(LeaveStatus.Approved, leave.Status);
            Assert.Equal(ManagerId, leave.ApproverId);
            Assert.Equal(new DateOnly(2026, 12, 25), leave.ApprovedAt);

            scenario.UnitOfWorkMock.Verify(u => u._LeaveRepository.GetByIdAsync(LeaveId, cts.Token), Times.Once());
            scenario.ValidateActualManagerMock.Verify(v => v.ValidateManager(ManagerId, EmployeeId, cts.Token), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(cts.Token), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u._LeaveRepository.UpdateAsync(leave), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(cts.Token), Times.Once());
            scenario.MediatorMock.Verify(
                m => m.Publish(It.Is<EmployeeLeaveApproved>(e => e.EmployeeLeave == leave), cts.Token),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.CommitTransactionAsync(cts.Token), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenSaveChangesThrowsException_ShouldRollbackAndRethrow()
        {
            var leave = CreateLeave(status: LeaveStatus.Pending);
            var scenario = CreateHandlerScenario(leave);
            using var cts = new CancellationTokenSource();

            scenario.UnitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Database failure"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new ApproveEmployeeLeaveCommand(LeaveId, ManagerId), cts.Token));

            Assert.Equal("Database failure", exception.Message);
            scenario.UnitOfWorkMock.Verify(u => u.RollbackTransactionAsync(cts.Token), Times.Once());
            scenario.MediatorMock.Verify(
                m => m.Publish(It.IsAny<EmployeeLeaveApproved>(), It.IsAny<CancellationToken>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenPublishThrowsException_ShouldRollbackAndRethrow()
        {
            var leave = CreateLeave(status: LeaveStatus.Pending);
            var scenario = CreateHandlerScenario(leave);
            using var cts = new CancellationTokenSource();

            scenario.MediatorMock
                .Setup(m => m.Publish(It.IsAny<EmployeeLeaveApproved>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Insufficient leave balance."));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new ApproveEmployeeLeaveCommand(LeaveId, ManagerId), cts.Token));

            Assert.Equal("Insufficient leave balance.", exception.Message);
            scenario.UnitOfWorkMock.Verify(u => u.RollbackTransactionAsync(cts.Token), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        #endregion

        #region Validator Tests

        [Fact]
        public void Validate_WhenLeaveIdAndManagerIdArePositive_ShouldPassValidation()
        {
            var validator = new ApproveEmployeeLeaveCommandValidator();
            var command = new ApproveEmployeeLeaveCommand(leaveId: 1, managerId: 2);

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public void Validate_WhenLeaveIdIsZeroOrNegative_ShouldFailValidation(int invalidLeaveId)
        {
            var validator = new ApproveEmployeeLeaveCommandValidator();
            var command = new ApproveEmployeeLeaveCommand(leaveId: invalidLeaveId, managerId: 2);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(ApproveEmployeeLeaveCommand.LeaveId)
                    && e.ErrorMessage == "Leave ID must be greater than 0.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public void Validate_WhenManagerIdIsZeroOrNegative_ShouldFailValidation(int invalidManagerId)
        {
            var validator = new ApproveEmployeeLeaveCommandValidator();
            var command = new ApproveEmployeeLeaveCommand(leaveId: 1, managerId: invalidManagerId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(ApproveEmployeeLeaveCommand.ManagerId)
                    && e.ErrorMessage == "Manager ID must be greater than 0.");
        }

        [Fact]
        public void Validate_WhenBothIdsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new ApproveEmployeeLeaveCommandValidator();
            var command = new ApproveEmployeeLeaveCommand(leaveId: 0, managerId: -5);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(ApproveEmployeeLeaveCommand.LeaveId));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(ApproveEmployeeLeaveCommand.ManagerId));
        }

        #endregion

        #region Manager Validator Tests

        [Fact]
        public async Task ValidateManager_WhenEmployeeNotFound_ShouldReturnFailure()
        {
            var scenario = CreateManagerValidatorScenario(employee: null);
            using var cts = new CancellationTokenSource();

            var result = await scenario.Validator.ValidateManager(ManagerId, EmployeeId, cts.Token);

            Assert.False(result.Success);
            Assert.Contains("Employee not found.", result.Errors);
        }

        [Fact]
        public async Task ValidateManager_WhenManagerMatchesEmployeeManagerId_ShouldReturnSuccess()
        {
            var employee = CreateEmployee(id: EmployeeId, managerId: ManagerId);
            var scenario = CreateManagerValidatorScenario(employee);
            using var cts = new CancellationTokenSource();

            var result = await scenario.Validator.ValidateManager(ManagerId, EmployeeId, cts.Token);

            Assert.True(result.Success);
            Assert.Equal("Manager validation successful.", result.Data);
            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.GetByIdAsync(EmployeeId, cts.Token),
                Times.Once());
        }

        [Theory]
        [InlineData(99)]
        [InlineData(null)]
        public async Task ValidateManager_WhenManagerDoesNotMatchEmployeeManagerId_ShouldReturnFailure(int? employeeManagerId)
        {
            var employee = CreateEmployee(id: EmployeeId, managerId: employeeManagerId);
            var scenario = CreateManagerValidatorScenario(employee);

            var result = await scenario.Validator.ValidateManager(ManagerId, EmployeeId, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("You are not authorized to approve this leave request.", result.Errors);
        }

        #endregion

        #region DeductLeaveBalanceHandler Tests

        [Theory]
        [InlineData(21, 5, 4, 9)]
        [InlineData(21, 18, 3, 21)]
        public async Task Handle_WhenLeaveBalanceHasSufficientDays_ShouldDeductUsedDaysAndSaveChanges(
            int totalAllocatedDays,
            int initialUsedDays,
            int requestedDays,
            int expectedUsedDays)
        {
            var balance = CreateLeaveBalance(
                employeeId: EmployeeId,
                leaveTypeId: LeaveTypeId,
                year: 2026,
                totalAllocatedDays: totalAllocatedDays,
                usedDays: initialUsedDays);
            var leave = CreateLeave(
                employeeId: EmployeeId,
                leaveTypeId: LeaveTypeId,
                totalDays: requestedDays,
                startDate: new DateOnly(2026, 6, 1));
            var scenario = CreateDeductBalanceScenario(balance);

            await scenario.Handler.Handle(new EmployeeLeaveApproved(leave), CancellationToken.None);

            Assert.Equal(expectedUsedDays, balance.UsedDays);
            scenario.UnitOfWorkMock.Verify(u => u._EmployeeLeaveBalanceRepository.UpdateAsync(balance), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once());
        }

        [Fact]
        public async Task Handle_WhenLeaveBalanceNotFound_ShouldThrowNotFoundExceptionAndNotSave()
        {
            var leave = CreateLeave(
                employeeId: EmployeeId,
                leaveTypeId: LeaveTypeId,
                startDate: new DateOnly(2026, 6, 1));
            var scenario = CreateDeductBalanceScenario(leaveBalance: null);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(new EmployeeLeaveApproved(leave), CancellationToken.None));

            Assert.Equal("Leave balance for Employee 20, LeaveType 1, Year 2026 was not found.", exception.Message);
            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeLeaveBalanceRepository.UpdateAsync(It.IsAny<EmployeeLeaveBalanceEntity>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenLeaveTotalDaysExceedsRemainingBalance_ShouldThrowInvalidOperationExceptionAndNotSave()
        {
            var balance = CreateLeaveBalance(totalAllocatedDays: 21, usedDays: 19);
            var leave = CreateLeave(totalDays: 3, startDate: new DateOnly(2026, 6, 1));
            var scenario = CreateDeductBalanceScenario(balance);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new EmployeeLeaveApproved(leave), CancellationToken.None));

            Assert.Equal("Insufficient leave balance. Remaining: 2 days, Requested: 3 days.", exception.Message);
            Assert.Equal(19, balance.UsedDays);
            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeLeaveBalanceRepository.UpdateAsync(It.IsAny<EmployeeLeaveBalanceEntity>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_ShouldQueryLeaveBalanceByEmployeeIdLeaveTypeIdAndYearWithNoTracking()
        {
            Expression<Func<EmployeeLeaveBalanceEntity, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var balance = CreateLeaveBalance(employeeId: EmployeeId, leaveTypeId: LeaveTypeId, year: 2026);
            var leave = CreateLeave(employeeId: EmployeeId, leaveTypeId: LeaveTypeId, totalDays: 2, startDate: new DateOnly(2026, 6, 1));
            var scenario = CreateDeductBalanceScenario(balance);
            using var cts = new CancellationTokenSource();

            scenario.UnitOfWorkMock
                .Setup(u => u._EmployeeLeaveBalanceRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeLeaveBalanceEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeLeaveBalanceEntity, object>>[]>()))
                .Callback<
                    Expression<Func<EmployeeLeaveBalanceEntity, bool>>,
                    bool,
                    CancellationToken,
                    Expression<Func<EmployeeLeaveBalanceEntity, object>>[]>((filter, trackChanges, _, _) =>
                {
                    capturedFilter = filter;
                    capturedTrackChanges = trackChanges;
                })
                .ReturnsAsync(balance);

            await scenario.Handler.Handle(new EmployeeLeaveApproved(leave), cts.Token);

            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeLeaveBalanceRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeLeaveBalanceEntity, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<EmployeeLeaveBalanceEntity, object>>[]>()),
                Times.Once());

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(CreateLeaveBalance(employeeId: 20, leaveTypeId: 1, year: 2026)));
            Assert.False(predicate(CreateLeaveBalance(employeeId: 21, leaveTypeId: 1, year: 2026)));
            Assert.False(predicate(CreateLeaveBalance(employeeId: 20, leaveTypeId: 2, year: 2026)));
            Assert.False(predicate(CreateLeaveBalance(employeeId: 20, leaveTypeId: 1, year: 2025)));
        }

        #endregion
    }
}
