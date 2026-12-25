using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Leave.Commands.SubmitLeaveRequest;
using HR.Application.Features.Leave.Services.ValidateLeaveBalance;
using HR.Application.Features.Leave.Services.ValidateNoOverlap;
using HR.Application.Features.Leave.Services.ValidatePastDate;
using HR.Application.Shared;
using HR.Domain.Data.Entities;
using HR.Domain.Data.Entities.Enums;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using EmployeeLeaveBalanceEntity = HR.Domain.Data.Entities.EmployeeLeaveBalance;
using LeaveEntity = HR.Domain.Data.Entities.Leave;

namespace HR.Tests.Features.Leaves
{
    public class SubmitLeaveRequestTests
    {
        private const int EmployeeId = 20;
        private const int LeaveTypeId = 1;
        private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

        private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => utcNow;
        }

        private static (
            SubmitLeaveRequestCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock,
            Mock<INoOverlapChecker> NoOverlapCheckerMock,
            Mock<ILeaveBalanceChecker> LeaveBalanceCheckerMock,
            Mock<IPastDateChecker> PastDateCheckerMock
        ) CreateHandlerScenario(
            LeaveType? leaveType,
            IReadOnlyList<LeaveEntity>? existingLeaves = null,
            ApiResponse<string>? overlapResult = null,
            ApiResponse<string>? balanceResult = null,
            ApiResponse<string>? pastDateResult = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var noOverlapCheckerMock = new Mock<INoOverlapChecker>();
            var leaveBalanceCheckerMock = new Mock<ILeaveBalanceChecker>();
            var pastDateCheckerMock = new Mock<IPastDateChecker>();

            unitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.GetAsync(
                    It.IsAny<Expression<Func<LeaveType, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()))
                .ReturnsAsync(leaveType);

            unitOfWorkMock
                .Setup(u => u._LeaveRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()))
                .ReturnsAsync(existingLeaves ?? new List<LeaveEntity>());

            unitOfWorkMock
                .Setup(u => u._LeaveRepository.AddAsync(It.IsAny<LeaveEntity>()))
                .Returns(Task.CompletedTask);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            noOverlapCheckerMock
                .Setup(c => c.ValidateNoOverlap(
                    It.IsAny<DateOnly>(),
                    It.IsAny<DateOnly>(),
                    It.IsAny<IReadOnlyList<LeaveEntity>>()))
                .Returns(overlapResult ?? ApiResponse<string>.SuccessResponse("No overlap detected."));

            leaveBalanceCheckerMock
                .Setup(c => c.ValidateLeaveBalanceAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(balanceResult ?? ApiResponse<string>.SuccessResponse("Leave balance is sufficient."));

            pastDateCheckerMock
                .Setup(c => c.ValidatePastDate(It.IsAny<DateOnly>(), It.IsAny<string>()))
                .Returns(pastDateResult ?? ApiResponse<string>.SuccessResponse("Leave start date is valid."));

            var handler = new SubmitLeaveRequestCommandHandler(
                unitOfWorkMock.Object,
                noOverlapCheckerMock.Object,
                leaveBalanceCheckerMock.Object,
                pastDateCheckerMock.Object);

            return (handler, unitOfWorkMock, noOverlapCheckerMock, leaveBalanceCheckerMock, pastDateCheckerMock);
        }

        private static (
            LeaveBalanceChecker Checker,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateLeaveBalanceCheckerScenario(
            EmployeeLeaveBalanceEntity? leaveBalance,
            IReadOnlyList<LeaveEntity>? pendingLeaves = null)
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
                .Setup(u => u._LeaveRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()))
                .ReturnsAsync(pendingLeaves ?? new List<LeaveEntity>());

            var checker = new LeaveBalanceChecker(unitOfWorkMock.Object);

            return (checker, unitOfWorkMock);
        }

        private static SubmitLeaveRequestCommand CreateRequest(
            int employeeId = EmployeeId,
            int leaveTypeId = LeaveTypeId,
            DateOnly? startDate = null,
            DateOnly? endDate = null,
            string reason = "Family vacation")
        {
            return new SubmitLeaveRequestCommand
            {
                EmployeeId = employeeId,
                LeaveTypeId = leaveTypeId,
                StartDate = startDate ?? new DateOnly(2026, 6, 1),
                EndDate = endDate ?? new DateOnly(2026, 6, 3),
                Reason = reason
            };
        }

        private static LeaveType CreateLeaveType(int id = LeaveTypeId, string name = "Annual Leave")
        {
            return new LeaveType
            {
                Id = id,
                Name = name,
                MaxDaysPerYear = 21
            };
        }

        private static LeaveEntity CreateLeave(
            int employeeId = EmployeeId,
            int leaveTypeId = LeaveTypeId,
            LeaveStatus status = LeaveStatus.Pending,
            DateOnly? startDate = null,
            DateOnly? endDate = null,
            int totalDays = 3)
        {
            var start = startDate ?? new DateOnly(2026, 6, 10);
            var end = endDate ?? new DateOnly(2026, 6, 15);
            return new LeaveEntity
            {
                Id = 1,
                EmployeeId = employeeId,
                LeaveTypeId = leaveTypeId,
                Status = status,
                StartDate = start,
                EndDate = end,
                TotalDays = totalDays,
                Reason = "Existing leave"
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

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenLeaveTypeNotFound_ShouldThrowNotFoundExceptionAndShortCircuit()
        {
            var scenario = CreateHandlerScenario(leaveType: null);
            var request = CreateRequest(leaveTypeId: 999);
            using var cts = new CancellationTokenSource();

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(request, cts.Token));

            Assert.Equal("LeaveType with Id = 999 was not found.", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()),
                Times.Never());
            scenario.NoOverlapCheckerMock.Verify(
                c => c.ValidateNoOverlap(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<IReadOnlyList<LeaveEntity>>()),
                Times.Never());
            scenario.LeaveBalanceCheckerMock.Verify(
                c => c.ValidateLeaveBalanceAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never());
            scenario.PastDateCheckerMock.Verify(
                c => c.ValidatePastDate(It.IsAny<DateOnly>(), It.IsAny<string>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u._LeaveRepository.AddAsync(It.IsAny<LeaveEntity>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenLeaveOverlapsExistingLeave_ShouldReturnFailureAndShortCircuit()
        {
            var overlapFailure = ApiResponse<string>.FailureResponse(
                new List<string> { "The requested leave period overlaps with an existing leave." });
            var scenario = CreateHandlerScenario(CreateLeaveType(), overlapResult: overlapFailure);

            var result = await scenario.Handler.Handle(CreateRequest(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("The requested leave period overlaps with an existing leave.", result.Errors);

            scenario.LeaveBalanceCheckerMock.Verify(
                c => c.ValidateLeaveBalanceAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never());
            scenario.PastDateCheckerMock.Verify(
                c => c.ValidatePastDate(It.IsAny<DateOnly>(), It.IsAny<string>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u._LeaveRepository.AddAsync(It.IsAny<LeaveEntity>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenRequestedRangeContainsOnlyFridays_ShouldReturnFailureAndShortCircuit()
        {
            var scenario = CreateHandlerScenario(CreateLeaveType());
            var friday = new DateOnly(2026, 6, 5); // Friday
            var request = CreateRequest(startDate: friday, endDate: friday);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("Leave request must include at least one working day.", result.Errors);

            scenario.LeaveBalanceCheckerMock.Verify(
                c => c.ValidateLeaveBalanceAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never());
            scenario.PastDateCheckerMock.Verify(
                c => c.ValidatePastDate(It.IsAny<DateOnly>(), It.IsAny<string>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u._LeaveRepository.AddAsync(It.IsAny<LeaveEntity>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenLeaveBalanceInsufficient_ShouldReturnFailureAndShortCircuit()
        {
            var balanceFailure = ApiResponse<string>.FailureResponse(
                new List<string> { "Insufficient leave balance. You have 1 days remaining for this leave type." });
            var scenario = CreateHandlerScenario(CreateLeaveType(), balanceResult: balanceFailure);

            var result = await scenario.Handler.Handle(CreateRequest(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("Insufficient leave balance. You have 1 days remaining for this leave type.", result.Errors);

            scenario.PastDateCheckerMock.Verify(
                c => c.ValidatePastDate(It.IsAny<DateOnly>(), It.IsAny<string>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u._LeaveRepository.AddAsync(It.IsAny<LeaveEntity>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenStartDateIsInPast_ShouldReturnFailureAndNotPersist()
        {
            var pastDateFailure = ApiResponse<string>.FailureResponse(
                new List<string> { "The requested leave start date is in the past and cannot be approved." });
            var scenario = CreateHandlerScenario(CreateLeaveType(name: "Annual Leave"), pastDateResult: pastDateFailure);

            var result = await scenario.Handler.Handle(CreateRequest(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("The requested leave start date is in the past and cannot be approved.", result.Errors);

            scenario.UnitOfWorkMock.Verify(u => u._LeaveRepository.AddAsync(It.IsAny<LeaveEntity>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_ShouldQueryNonRejectedLeavesForEmployeeAcrossAllLeaveTypes()
        {
            Expression<Func<LeaveEntity, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var scenario = CreateHandlerScenario(CreateLeaveType());
            using var cts = new CancellationTokenSource();

            scenario.UnitOfWorkMock
                .Setup(u => u._LeaveRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()))
                .Callback<
                    Expression<Func<LeaveEntity, bool>>?,
                    string?,
                    bool,
                    bool,
                    CancellationToken,
                    Expression<Func<LeaveEntity, object>>[]>((filter, _, _, trackChanges, _, _) =>
                {
                    capturedFilter = filter;
                    capturedTrackChanges = trackChanges;
                })
                .ReturnsAsync(new List<LeaveEntity>());

            await scenario.Handler.Handle(CreateRequest(employeeId: EmployeeId, leaveTypeId: LeaveTypeId), cts.Token);

            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    null,
                    false,
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()),
                Times.Once());

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(CreateLeave(employeeId: EmployeeId, leaveTypeId: LeaveTypeId, status: LeaveStatus.Pending)));
            Assert.True(predicate(CreateLeave(employeeId: EmployeeId, leaveTypeId: 99, status: LeaveStatus.Approved)));
            Assert.False(predicate(CreateLeave(employeeId: EmployeeId, leaveTypeId: LeaveTypeId, status: LeaveStatus.Rejected)));
            Assert.False(predicate(CreateLeave(employeeId: EmployeeId + 1, leaveTypeId: LeaveTypeId, status: LeaveStatus.Pending)));
        }

        [Theory]
        [InlineData("2026-06-01", "2026-06-01", 1)] // Single weekday (Mon)
        [InlineData("2026-06-04", "2026-06-06", 2)] // Thu - Sat (excludes Fri)
        [InlineData("2026-06-01", "2026-06-07", 6)] // Full week Mon - Sun (excludes Fri)
        public async Task Handle_WhenRequestIsValid_ShouldCalculateWorkingDaysExcludingFridaysAndPersistPendingLeave(
            string startDateStr,
            string endDateStr,
            int expectedDays)
        {
            var startDate = DateOnly.Parse(startDateStr);
            var endDate = DateOnly.Parse(endDateStr);
            var leaveType = CreateLeaveType(id: LeaveTypeId, name: "Annual Leave");
            var scenario = CreateHandlerScenario(leaveType);
            LeaveEntity? capturedLeave = null;
            using var cts = new CancellationTokenSource();

            scenario.UnitOfWorkMock
                .Setup(u => u._LeaveRepository.AddAsync(It.IsAny<LeaveEntity>()))
                .Callback<LeaveEntity>(l => capturedLeave = l)
                .Returns(Task.CompletedTask);

            var request = CreateRequest(
                employeeId: EmployeeId,
                leaveTypeId: LeaveTypeId,
                startDate: startDate,
                endDate: endDate,
                reason: "Summer break");

            var result = await scenario.Handler.Handle(request, cts.Token);

            Assert.True(result.Success);
            Assert.Equal("Leave request submitted successfully.", result.Data);
            Assert.NotNull(capturedLeave);
            Assert.Equal(EmployeeId, capturedLeave!.EmployeeId);
            Assert.Equal(LeaveTypeId, capturedLeave.LeaveTypeId);
            Assert.Equal(startDate, capturedLeave.StartDate);
            Assert.Equal(endDate, capturedLeave.EndDate);
            Assert.Equal("Summer break", capturedLeave.Reason);
            Assert.Equal(LeaveStatus.Pending, capturedLeave.Status);
            Assert.Equal(expectedDays, capturedLeave.TotalDays);

            scenario.LeaveBalanceCheckerMock.Verify(
                c => c.ValidateLeaveBalanceAsync(LeaveTypeId, expectedDays, EmployeeId, startDate.Year, cts.Token),
                Times.Once());
            scenario.PastDateCheckerMock.Verify(
                c => c.ValidatePastDate(startDate, "Annual Leave"),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u._LeaveRepository.AddAsync(It.IsAny<LeaveEntity>()), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(cts.Token), Times.Once());
        }

        #endregion

        #region Validator Tests

        [Theory]
        [InlineData("2026-06-01", "2026-06-05", 10)]
        [InlineData("2026-06-01", "2026-06-01", 500)]
        public void Validate_WhenCommandIsValid_ShouldPassValidation(
            string startDateStr,
            string endDateStr,
            int reasonLength)
        {
            var validator = new SubmitLeaveRequestCommandValidator();
            var command = CreateRequest(
                employeeId: 1,
                leaveTypeId: 1,
                startDate: DateOnly.Parse(startDateStr),
                endDate: DateOnly.Parse(endDateStr),
                reason: new string('R', reasonLength));

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public void Validate_WhenEmployeeIdIsZeroOrNegative_ShouldFailValidation(int invalidEmployeeId)
        {
            var validator = new SubmitLeaveRequestCommandValidator();
            var command = CreateRequest(employeeId: invalidEmployeeId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(SubmitLeaveRequestCommand.EmployeeId)
                    && e.ErrorMessage == "Employee ID must be greater than 0.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public void Validate_WhenLeaveTypeIdIsZeroOrNegative_ShouldFailValidation(int invalidLeaveTypeId)
        {
            var validator = new SubmitLeaveRequestCommandValidator();
            var command = CreateRequest(leaveTypeId: invalidLeaveTypeId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(SubmitLeaveRequestCommand.LeaveTypeId)
                    && e.ErrorMessage == "Leave type ID must be greater than 0.");
        }

        [Fact]
        public void Validate_WhenStartDateIsAfterEndDate_ShouldFailValidation()
        {
            var validator = new SubmitLeaveRequestCommandValidator();
            var command = CreateRequest(
                startDate: new DateOnly(2026, 6, 10),
                endDate: new DateOnly(2026, 6, 5));

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(SubmitLeaveRequestCommand.StartDate)
                    && e.ErrorMessage == "Start date must be before or equal to end date.");
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(SubmitLeaveRequestCommand.EndDate)
                    && e.ErrorMessage == "End date must be after or equal to start date.");
        }

        [Fact]
        public void Validate_WhenStartDateOrEndDateIsDefault_ShouldFailValidation()
        {
            var validator = new SubmitLeaveRequestCommandValidator();
            var command = CreateRequest(startDate: default(DateOnly), endDate: default(DateOnly));

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(SubmitLeaveRequestCommand.StartDate)
                    && e.ErrorMessage == "Start date is required.");
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(SubmitLeaveRequestCommand.EndDate)
                    && e.ErrorMessage == "End date is required.");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_WhenReasonIsNullOrEmptyOrWhitespace_ShouldFailValidation(string? invalidReason)
        {
            var validator = new SubmitLeaveRequestCommandValidator();
            var command = CreateRequest(reason: invalidReason!);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(SubmitLeaveRequestCommand.Reason)
                    && e.ErrorMessage == "Reason is required.");
        }

        [Fact]
        public void Validate_WhenReasonExceeds500Characters_ShouldFailValidation()
        {
            var validator = new SubmitLeaveRequestCommandValidator();
            var command = CreateRequest(reason: new string('R', 501));

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(SubmitLeaveRequestCommand.Reason)
                    && e.ErrorMessage == "Reason cannot exceed 500 characters.");
        }

        [Fact]
        public void Validate_WhenMultipleFieldsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new SubmitLeaveRequestCommandValidator();
            var command = CreateRequest(
                employeeId: 0,
                leaveTypeId: 0,
                startDate: new DateOnly(2026, 6, 10),
                endDate: new DateOnly(2026, 6, 5),
                reason: "");

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(SubmitLeaveRequestCommand.EmployeeId));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(SubmitLeaveRequestCommand.LeaveTypeId));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(SubmitLeaveRequestCommand.StartDate));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(SubmitLeaveRequestCommand.EndDate));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(SubmitLeaveRequestCommand.Reason));
        }

        #endregion

        #region NoOverlapChecker Tests

        [Fact]
        public void ValidateNoOverlap_WhenNoExistingLeaves_ShouldReturnSuccess()
        {
            var checker = new NoOverlapChecker();

            var result = checker.ValidateNoOverlap(
                new DateOnly(2026, 6, 1),
                new DateOnly(2026, 6, 5),
                new List<LeaveEntity>());

            Assert.True(result.Success);
            Assert.Equal("No overlap detected.", result.Data);
        }

        [Theory]
        [InlineData("2026-06-01", "2026-06-09")] // Strictly before
        [InlineData("2026-06-16", "2026-06-20")] // Strictly after
        public void ValidateNoOverlap_WhenRequestedPeriodDoesNotOverlap_ShouldReturnSuccess(
            string startDateStr,
            string endDateStr)
        {
            var checker = new NoOverlapChecker();
            var existingLeaves = new List<LeaveEntity>
            {
                CreateLeave(startDate: new DateOnly(2026, 6, 10), endDate: new DateOnly(2026, 6, 15))
            };

            var result = checker.ValidateNoOverlap(
                DateOnly.Parse(startDateStr),
                DateOnly.Parse(endDateStr),
                existingLeaves);

            Assert.True(result.Success);
            Assert.Equal("No overlap detected.", result.Data);
        }

        [Theory]
        [InlineData("2026-06-10", "2026-06-15")] // Exact same
        [InlineData("2026-06-05", "2026-06-10")] // Touching start boundary
        [InlineData("2026-06-15", "2026-06-20")] // Touching end boundary
        [InlineData("2026-06-12", "2026-06-18")] // Partial overlap
        [InlineData("2026-06-11", "2026-06-14")] // Fully contained
        [InlineData("2026-06-08", "2026-06-18")] // Fully enveloping
        public void ValidateNoOverlap_WhenRequestedPeriodOverlapsExistingLeave_ShouldReturnFailure(
            string startDateStr,
            string endDateStr)
        {
            var checker = new NoOverlapChecker();
            var existingLeaves = new List<LeaveEntity>
            {
                CreateLeave(startDate: new DateOnly(2026, 6, 10), endDate: new DateOnly(2026, 6, 15))
            };

            var result = checker.ValidateNoOverlap(
                DateOnly.Parse(startDateStr),
                DateOnly.Parse(endDateStr),
                existingLeaves);

            Assert.False(result.Success);
            Assert.Contains("The requested leave period overlaps with an existing leave.", result.Errors);
        }

        #endregion

        #region LeaveBalanceChecker Tests

        [Fact]
        public async Task ValidateLeaveBalanceAsync_WhenBalanceNotFound_ShouldReturnFailureWithoutQueryingPendingLeaves()
        {
            var scenario = CreateLeaveBalanceCheckerScenario(leaveBalance: null);

            var result = await scenario.Checker.ValidateLeaveBalanceAsync(
                LeaveTypeId,
                requestedDays: 3,
                EmployeeId,
                year: 2026,
                CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("Leave balance not found for the specified leave type.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()),
                Times.Never());
        }

        [Theory]
        [InlineData(21, 5, 3, 2, 10)] // remaining = 11, requested = 10
        [InlineData(21, 10, 5, 0, 6)] // remaining = 6, requested = 6 (exact boundary)
        public async Task ValidateLeaveBalanceAsync_WhenRequestedDaysWithinOrEqualToRemainingAfterPending_ShouldReturnSuccess(
            int allocated,
            int used,
            int pending1,
            int pending2,
            int requestedDays)
        {
            var balance = CreateLeaveBalance(totalAllocatedDays: allocated, usedDays: used);
            var pendingLeaves = new List<LeaveEntity>
            {
                CreateLeave(status: LeaveStatus.Pending, totalDays: pending1),
                CreateLeave(status: LeaveStatus.Pending, totalDays: pending2)
            };
            var scenario = CreateLeaveBalanceCheckerScenario(balance, pendingLeaves);

            var result = await scenario.Checker.ValidateLeaveBalanceAsync(
                LeaveTypeId,
                requestedDays,
                EmployeeId,
                year: 2026,
                CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Leave balance is sufficient.", result.Data);
        }

        [Fact]
        public async Task ValidateLeaveBalanceAsync_WhenRequestedDaysExceedRemainingAfterPending_ShouldReturnFailure()
        {
            var balance = CreateLeaveBalance(totalAllocatedDays: 21, usedDays: 14);
            var pendingLeaves = new List<LeaveEntity>
            {
                CreateLeave(status: LeaveStatus.Pending, totalDays: 2),
                CreateLeave(status: LeaveStatus.Pending, totalDays: 2)
            };
            var scenario = CreateLeaveBalanceCheckerScenario(balance, pendingLeaves);

            var result = await scenario.Checker.ValidateLeaveBalanceAsync(
                LeaveTypeId,
                requestedDays: 4,
                EmployeeId,
                year: 2026,
                CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("Insufficient leave balance. You have 3 days remaining for this leave type.", result.Errors);
        }

        [Fact]
        public async Task ValidateLeaveBalanceAsync_ShouldFilterBalanceAndPendingLeavesByEmployeeLeaveTypeYearAndPendingStatus()
        {
            Expression<Func<EmployeeLeaveBalanceEntity, bool>>? capturedBalanceFilter = null;
            Expression<Func<LeaveEntity, bool>>? capturedPendingFilter = null;
            var balance = CreateLeaveBalance(employeeId: EmployeeId, leaveTypeId: LeaveTypeId, year: 2026);
            var scenario = CreateLeaveBalanceCheckerScenario(balance);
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
                    Expression<Func<EmployeeLeaveBalanceEntity, object>>[]>((filter, _, _, _) => capturedBalanceFilter = filter)
                .ReturnsAsync(balance);

            scenario.UnitOfWorkMock
                .Setup(u => u._LeaveRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()))
                .Callback<
                    Expression<Func<LeaveEntity, bool>>?,
                    string?,
                    bool,
                    bool,
                    CancellationToken,
                    Expression<Func<LeaveEntity, object>>[]>((filter, _, _, _, _, _) => capturedPendingFilter = filter)
                .ReturnsAsync(new List<LeaveEntity>());

            await scenario.Checker.ValidateLeaveBalanceAsync(LeaveTypeId, 2, EmployeeId, 2026, cts.Token);

            Assert.NotNull(capturedBalanceFilter);
            Assert.NotNull(capturedPendingFilter);

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeLeaveBalanceRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeLeaveBalanceEntity, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<EmployeeLeaveBalanceEntity, object>>[]>()),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LeaveEntity, bool>>?>(),
                    null,
                    false,
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<LeaveEntity, object>>[]>()),
                Times.Once());

            var balancePredicate = capturedBalanceFilter!.Compile();
            Assert.True(balancePredicate(CreateLeaveBalance(employeeId: 20, leaveTypeId: 1, year: 2026)));
            Assert.False(balancePredicate(CreateLeaveBalance(employeeId: 21, leaveTypeId: 1, year: 2026)));
            Assert.False(balancePredicate(CreateLeaveBalance(employeeId: 20, leaveTypeId: 2, year: 2026)));
            Assert.False(balancePredicate(CreateLeaveBalance(employeeId: 20, leaveTypeId: 1, year: 2025)));

            var pendingPredicate = capturedPendingFilter!.Compile();
            Assert.True(pendingPredicate(CreateLeave(employeeId: 20, leaveTypeId: 1, status: LeaveStatus.Pending, startDate: new DateOnly(2026, 5, 1))));
            Assert.False(pendingPredicate(CreateLeave(employeeId: 20, leaveTypeId: 1, status: LeaveStatus.Approved, startDate: new DateOnly(2026, 5, 1))));
            Assert.False(pendingPredicate(CreateLeave(employeeId: 20, leaveTypeId: 1, status: LeaveStatus.Rejected, startDate: new DateOnly(2026, 5, 1))));
            Assert.False(pendingPredicate(CreateLeave(employeeId: 20, leaveTypeId: 2, status: LeaveStatus.Pending, startDate: new DateOnly(2026, 5, 1))));
            Assert.False(pendingPredicate(CreateLeave(employeeId: 21, leaveTypeId: 1, status: LeaveStatus.Pending, startDate: new DateOnly(2026, 5, 1))));
            Assert.False(pendingPredicate(CreateLeave(employeeId: 20, leaveTypeId: 1, status: LeaveStatus.Pending, startDate: new DateOnly(2025, 5, 1))));
        }

        #endregion

        #region PastDateChecker Tests

        [Theory]
        [InlineData("2026-12-25")] // Today
        [InlineData("2026-12-30")] // Future
        public void ValidatePastDate_WhenStartDateIsTodayOrFuture_ShouldReturnSuccess(string startDateStr)
        {
            var checker = new PastDateChecker(new FixedTimeProvider(FixedUtcNow));

            var result = checker.ValidatePastDate(DateOnly.Parse(startDateStr), "Annual Leave");

            Assert.True(result.Success);
            Assert.Equal("Leave start date is valid.", result.Data);
        }

        [Theory]
        [InlineData("Sick Leave")]
        [InlineData("sick leave")]
        [InlineData("SICK LEAVE")]
        public void ValidatePastDate_WhenStartDateIsInPastAndLeaveTypeIsSickLeaveCaseInsensitive_ShouldReturnSuccess(
            string leaveTypeName)
        {
            var checker = new PastDateChecker(new FixedTimeProvider(FixedUtcNow));

            var result = checker.ValidatePastDate(new DateOnly(2026, 12, 20), leaveTypeName);

            Assert.True(result.Success);
            Assert.Equal("Leave start date is valid.", result.Data);
        }

        [Fact]
        public void ValidatePastDate_WhenStartDateIsInPastAndLeaveTypeIsNotSickLeave_ShouldReturnFailure()
        {
            var checker = new PastDateChecker(new FixedTimeProvider(FixedUtcNow));

            var result = checker.ValidatePastDate(new DateOnly(2026, 12, 24), "Annual Leave");

            Assert.False(result.Success);
            Assert.Contains("The requested leave start date is in the past and cannot be approved.", result.Errors);
        }

        #endregion
    }
}
