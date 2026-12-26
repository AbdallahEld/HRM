using HR.Application.Features.LeaveTypes.DTOs;
using HR.Application.Features.LeaveTypes.Queries.GetAllLeaveTypes;
using HR.Domain.Data.Entities;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;

namespace HR.Tests.Features.LeaveTypes
{
    public class GetAllLeaveTypesTests
    {
        private static (
            GetAllLeaveTypesQueryHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(IReadOnlyList<LeaveType> leaveTypes)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LeaveType, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()))
                .ReturnsAsync(leaveTypes);

            var handler = new GetAllLeaveTypesQueryHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static LeaveType CreateLeaveType(
            int id,
            string name,
            int maxDaysPerYear,
            bool isPaid,
            bool carryOverAllowed,
            bool requiresApproval)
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

        #region Query Handler Tests

        [Fact]
        public async Task Handle_WhenLeaveTypesExist_ShouldReturnMaterializedMappedLeaveTypeReadDTOs()
        {
            var leaveTypes = new List<LeaveType>
            {
                CreateLeaveType(
                    id: 1,
                    name: "Annual Leave",
                    maxDaysPerYear: 21,
                    isPaid: true,
                    carryOverAllowed: true,
                    requiresApproval: true),
                CreateLeaveType(
                    id: 2,
                    name: "Unpaid Leave",
                    maxDaysPerYear: 10,
                    isPaid: false,
                    carryOverAllowed: false,
                    requiresApproval: false)
            };

            var scenario = CreateHandlerScenario(leaveTypes);

            var result = await scenario.Handler.Handle(new GetAllLeaveTypesQuery(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Leave types retrieved successfully.", result.Message);
            Assert.Null(result.Errors);

            var items = Assert.IsType<List<LeaveTypeReadDTO>>(result.Data);
            Assert.Equal(2, items.Count);

            Assert.Equal(1, items[0].Id);
            Assert.Equal("Annual Leave", items[0].Name);
            Assert.Equal(21, items[0].MaxDaysPerYear);
            Assert.True(items[0].IsPaid);
            Assert.True(items[0].CarryOverAllowed);
            Assert.True(items[0].RequiresApproval);

            Assert.Equal(2, items[1].Id);
            Assert.Equal("Unpaid Leave", items[1].Name);
            Assert.Equal(10, items[1].MaxDaysPerYear);
            Assert.False(items[1].IsPaid);
            Assert.False(items[1].CarryOverAllowed);
            Assert.False(items[1].RequiresApproval);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.GetAllAsync(
                    null,
                    nameof(LeaveType.Name),
                    false,
                    false,
                    CancellationToken.None,
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenNoLeaveTypesExist_ShouldReturnEmptySuccessResponse()
        {
            var scenario = CreateHandlerScenario(new List<LeaveType>());

            var result = await scenario.Handler.Handle(new GetAllLeaveTypesQuery(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Leave types retrieved successfully.", result.Message);
            Assert.Null(result.Errors);

            var items = Assert.IsType<List<LeaveTypeReadDTO>>(result.Data);
            Assert.Empty(items);
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToRepository()
        {
            var scenario = CreateHandlerScenario(new List<LeaveType>());
            using var cts = new CancellationTokenSource();

            await scenario.Handler.Handle(new GetAllLeaveTypesQuery(), cts.Token);

            scenario.UnitOfWorkMock.Verify(
                u => u._LeaveTypeRepository.GetAllAsync(
                    null,
                    nameof(LeaveType.Name),
                    false,
                    false,
                    cts.Token,
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrowsException_ShouldPropagateException()
        {
            var scenario = CreateHandlerScenario(new List<LeaveType>());

            scenario.UnitOfWorkMock
                .Setup(u => u._LeaveTypeRepository.GetAllAsync(
                    It.IsAny<Expression<Func<LeaveType, bool>>?>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<LeaveType, object>>[]>()))
                .ThrowsAsync(new InvalidOperationException("Database failure"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new GetAllLeaveTypesQuery(), CancellationToken.None));

            Assert.Equal("Database failure", exception.Message);
        }

        #endregion
    }
}
