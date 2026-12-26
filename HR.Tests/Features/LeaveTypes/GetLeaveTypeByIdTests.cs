using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.LeaveTypes.Queries.GetLeaveTypeById;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;

namespace HR.Tests.Features.LeaveTypes
{
    public class GetLeaveTypeByIdTests
    {
        private const int LeaveTypeId = 5;

        private static (
            GetLeaveTypeByIdQueryHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(LeaveType? existingLeaveType)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.GetAsync(
                    It.IsAny<Expression<Func<LeaveType, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()))
                .ReturnsAsync(existingLeaveType);

            var handler = new GetLeaveTypeByIdQueryHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static LeaveType CreateLeaveType(
            int id = LeaveTypeId,
            string name = "Annual Leave",
            int maxDaysPerYear = 21,
            bool isPaid = true,
            bool carryOverAllowed = true,
            bool requiresApproval = true)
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

        #region Query Tests

        [Fact]
        public void Constructor_ShouldInitializeIdProperty()
        {
            var query = new GetLeaveTypeByIdQuery(LeaveTypeId);

            Assert.Equal(LeaveTypeId, query.Id);
        }

        #endregion

        #region Query Handler Tests

        [Fact]
        public async Task Handle_WhenLeaveTypeNotFound_ShouldThrowNotFoundException()
        {
            var scenario = CreateHandlerScenario(existingLeaveType: null);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(new GetLeaveTypeByIdQuery(999), CancellationToken.None));

            Assert.Equal("LeaveType with Id = 999 was not found.", exception.Message);
        }

        [Fact]
        public async Task Handle_WhenLeaveTypeExists_ShouldQueryUntrackedAndReturnMappedLeaveTypeReadDTO()
        {
            Expression<Func<LeaveType, bool>>? capturedFilter = null;
            bool? capturedTrackChanges = null;
            var existing = CreateLeaveType(
                id: LeaveTypeId,
                name: "Annual Leave",
                maxDaysPerYear: 21,
                isPaid: true,
                carryOverAllowed: true,
                requiresApproval: true);
            var scenario = CreateHandlerScenario(existing);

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
                .ReturnsAsync(existing);

            var result = await scenario.Handler.Handle(new GetLeaveTypeByIdQuery(LeaveTypeId), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Leave type retrieved successfully", result.Message);
            Assert.Null(result.Errors);
            Assert.NotNull(result.Data);
            Assert.Equal(LeaveTypeId, result.Data.Id);
            Assert.Equal("Annual Leave", result.Data.Name);
            Assert.Equal(21, result.Data.MaxDaysPerYear);
            Assert.True(result.Data.IsPaid);
            Assert.True(result.Data.CarryOverAllowed);
            Assert.True(result.Data.RequiresApproval);

            Assert.NotNull(capturedFilter);
            Assert.False(capturedTrackChanges);

            var predicate = capturedFilter!.Compile();
            Assert.True(predicate(CreateLeaveType(id: LeaveTypeId)));
            Assert.False(predicate(CreateLeaveType(id: LeaveTypeId + 1)));
        }

        [Fact]
        public async Task Handle_WhenBooleanFlagsAreFalse_ShouldMapAllFlagsAccurately()
        {
            var existing = CreateLeaveType(
                id: 6,
                name: "Unpaid Leave",
                maxDaysPerYear: 10,
                isPaid: false,
                carryOverAllowed: false,
                requiresApproval: false);
            var scenario = CreateHandlerScenario(existing);

            var result = await scenario.Handler.Handle(new GetLeaveTypeByIdQuery(6), CancellationToken.None);

            Assert.True(result.Success);
            Assert.NotNull(result.Data);
            Assert.False(result.Data.IsPaid);
            Assert.False(result.Data.CarryOverAllowed);
            Assert.False(result.Data.RequiresApproval);
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToRepository()
        {
            var existing = CreateLeaveType();
            var scenario = CreateHandlerScenario(existing);
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(new GetLeaveTypeByIdQuery(LeaveTypeId), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.GetAsync(
                    It.IsAny<Expression<Func<LeaveType, bool>>>(),
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario(existingLeaveType: null);

            scenario.UnitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.GetAsync(
                    It.IsAny<Expression<Func<LeaveType, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()))
                .ThrowsAsync(new InvalidOperationException("Database failure"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new GetLeaveTypeByIdQuery(LeaveTypeId), CancellationToken.None));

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
            var validator = new GetLeaveTypeByIdQueryValidator();
            var query = new GetLeaveTypeByIdQuery(validId);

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
            var validator = new GetLeaveTypeByIdQueryValidator();
            var query = new GetLeaveTypeByIdQuery(invalidId);

            var result = validator.Validate(query);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(GetLeaveTypeByIdQuery.Id)
                    && e.ErrorMessage == "Leave type ID must be greater than 0.");
        }

        #endregion
    }
}
