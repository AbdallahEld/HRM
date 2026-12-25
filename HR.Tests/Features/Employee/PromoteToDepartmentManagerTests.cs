using HR.Application.Common.Constants;
using HR.Application.Common.Interfaces;
using HR.Application.Features.Employee.Commands.PromoteToDepartmentManager;
using HR.Application.Shared;
using HR.Domain.Data.Entities.Enums;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using DepartmentEntity = HR.Domain.Data.Entities.Department;
using EmployeeEntity = HR.Domain.Data.Entities.Employee;

namespace HR.Tests.Features.Employee
{
    public class PromoteToDepartmentManagerTests
    {
        private const int EmployeeId = 10;
        private const int DepartmentId = 5;
        private const int ParentDepartmentId = 1;
        private const int OldManagerId = 2;

        private static (
            PromoteToDepartmentManagerCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock,
            Mock<IUserRoleService> UserRoleServiceMock
        ) CreateHandlerScenario(
            EmployeeEntity? employee,
            DepartmentEntity[]? departments = null,
            ApiResponse<bool>? removeRoleResult = null,
            ApiResponse<bool>? addRoleResult = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var userRoleServiceMock = new Mock<IUserRoleService>();
            var deptList = departments ?? Array.Empty<DepartmentEntity>();

            unitOfWorkMock
                .Setup(u => u._EmployeeRepository.GetAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<EmployeeEntity, object>>[]>()))
                .ReturnsAsync(employee);

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()))
                .ReturnsAsync((
                    Expression<Func<DepartmentEntity, bool>> filter,
                    bool _,
                    CancellationToken _,
                    Expression<Func<DepartmentEntity, object>>[] _) =>
                    deptList.FirstOrDefault(filter.Compile()));

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            unitOfWorkMock
                .Setup(u => u._EmployeeRepository.AssignManagerToDepartmentEmployeesAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            unitOfWorkMock
                .Setup(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            unitOfWorkMock
                .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            unitOfWorkMock
                .Setup(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            userRoleServiceMock
                .Setup(r => r.RemoveRoleByEmployeeIdAsync(
                    It.IsAny<int>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(removeRoleResult ?? ApiResponse<bool>.SuccessResponse(true, "Role removed successfully."));

            userRoleServiceMock
                .Setup(r => r.AddRoleByEmployeeIdAsync(
                    It.IsAny<int>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(addRoleResult ?? ApiResponse<bool>.SuccessResponse(true, "Role assigned successfully."));

            var handler = new PromoteToDepartmentManagerCommandHandler(
                unitOfWorkMock.Object,
                userRoleServiceMock.Object);

            return (handler, unitOfWorkMock, userRoleServiceMock);
        }

        private static EmployeeEntity CreateEmployee(
            int id = EmployeeId,
            int departmentId = DepartmentId,
            int? managerId = OldManagerId,
            EmploymentStatus status = EmploymentStatus.Active)
        {
            return new EmployeeEntity
            {
                Id = id,
                FirstName = "John",
                LastName = "Doe",
                DepartmentId = departmentId,
                ManagerId = managerId,
                EmploymentStatus = status
            };
        }

        private static DepartmentEntity CreateDepartment(
            int id = DepartmentId,
            string name = "Engineering",
            int? parentDepartmentId = null,
            int? managerId = null)
        {
            return new DepartmentEntity
            {
                Id = id,
                Name = name,
                CostCenter = $"CC-{id}",
                ParentDepartmentId = parentDepartmentId,
                ManagerId = managerId
            };
        }

        private static PromoteToDepartmentManagerCommand CreateCommand(int employeeId = EmployeeId)
            => new() { EmployeeId = employeeId };

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenEmployeeNotFound_ShouldReturnFailureWithoutStartingTransaction()
        {
            var scenario = CreateHandlerScenario(employee: null);

            var result = await scenario.Handler.Handle(CreateCommand(999), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("Employee not found.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.GetAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());

            scenario.UserRoleServiceMock.Verify(
                r => r.RemoveRoleByEmployeeIdAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Never());
            scenario.UserRoleServiceMock.Verify(
                r => r.AddRoleByEmployeeIdAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenEmployeeIsTerminated_ShouldReturnFailureWithoutStartingTransaction()
        {
            var employee = CreateEmployee(status: EmploymentStatus.Terminated);
            var scenario = CreateHandlerScenario(employee);

            var result = await scenario.Handler.Handle(CreateCommand(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("Terminated employees cannot be promoted to department manager.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.GetAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<Expression<Func<DepartmentEntity, object>>[]>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenDepartmentNotFound_ShouldReturnFailureWithoutStartingTransaction()
        {
            var employee = CreateEmployee(departmentId: 99);
            var scenario = CreateHandlerScenario(employee, departments: Array.Empty<DepartmentEntity>());

            var result = await scenario.Handler.Handle(CreateCommand(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("Employee is not assigned to a valid department.", result.Errors);

            scenario.UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenEmployeeIsAlreadyDepartmentManager_ShouldReturnFailureWithoutStartingTransaction()
        {
            var employee = CreateEmployee(id: EmployeeId, departmentId: DepartmentId);
            var department = CreateDepartment(id: DepartmentId, managerId: EmployeeId);
            var scenario = CreateHandlerScenario(employee, new[] { department });

            var result = await scenario.Handler.Handle(CreateCommand(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("This employee is already the manager of their department.", result.Errors);

            scenario.UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenEmployeeAlreadyManagesAnotherDepartment_ShouldReturnFailureWithoutStartingTransaction()
        {
            var employee = CreateEmployee(id: EmployeeId, departmentId: DepartmentId);
            var department = CreateDepartment(id: DepartmentId, managerId: null);
            var otherManagedDepartment = CreateDepartment(id: 8, name: "HR", managerId: EmployeeId);
            var scenario = CreateHandlerScenario(employee, new[] { department, otherManagedDepartment });

            var result = await scenario.Handler.Handle(CreateCommand(), CancellationToken.None);

            Assert.False(result.Success);
            Assert.Contains("This employee already manages another department.", result.Errors);

            scenario.UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never());
            scenario.UserRoleServiceMock.Verify(
                r => r.AddRoleByEmployeeIdAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenDepartmentIsRootDepartment_ShouldClearEmployeeManagerIdAndCommit()
        {
            var employee = CreateEmployee(id: EmployeeId, departmentId: DepartmentId, managerId: OldManagerId);
            var department = CreateDepartment(id: DepartmentId, name: "Engineering", parentDepartmentId: null, managerId: null);
            var scenario = CreateHandlerScenario(employee, new[] { department });
            using var cts = new CancellationTokenSource();

            var result = await scenario.Handler.Handle(CreateCommand(), cts.Token);

            Assert.True(result.Success);
            Assert.Equal(EmployeeId, result.Data);
            Assert.Equal("Employee promoted to Manager of 'Engineering' department successfully", result.Message);
            Assert.Null(employee.ManagerId);
            Assert.Equal(EmployeeId, department.ManagerId);

            scenario.UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(cts.Token), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u._DepartmentRepository.UpdateAsync(department), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u._EmployeeRepository.UpdateAsync(employee), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.SaveChangesAsync(cts.Token), Times.Once());
            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.AssignManagerToDepartmentEmployeesAsync(DepartmentId, EmployeeId, cts.Token),
                Times.Once());
            scenario.UserRoleServiceMock.Verify(
                r => r.RemoveRoleByEmployeeIdAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Never());
            scenario.UserRoleServiceMock.Verify(
                r => r.AddRoleByEmployeeIdAsync(EmployeeId, SystemRoles.DepartmentHead, cts.Token),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.CommitTransactionAsync(cts.Token), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenDepartmentHasParentWithManager_ShouldAssignParentManagerAsEmployeeManager()
        {
            var employee = CreateEmployee(id: EmployeeId, departmentId: DepartmentId);
            var parentDepartment = CreateDepartment(id: ParentDepartmentId, name: "Technology", managerId: 100);
            var department = CreateDepartment(id: DepartmentId, name: "Backend", parentDepartmentId: ParentDepartmentId, managerId: null);
            var scenario = CreateHandlerScenario(employee, new[] { department, parentDepartment });

            var result = await scenario.Handler.Handle(CreateCommand(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(100, employee.ManagerId);
            Assert.Equal(EmployeeId, department.ManagerId);

            scenario.UnitOfWorkMock.Verify(u => u.CommitTransactionAsync(CancellationToken.None), Times.Once());
        }

        [Fact]
        public async Task Handle_WhenDepartmentHasParentWithoutManager_ShouldSetEmployeeManagerIdToNull()
        {
            var employee = CreateEmployee(id: EmployeeId, departmentId: DepartmentId, managerId: OldManagerId);
            var parentDepartment = CreateDepartment(id: ParentDepartmentId, name: "Technology", managerId: null);
            var department = CreateDepartment(id: DepartmentId, name: "Backend", parentDepartmentId: ParentDepartmentId, managerId: null);
            var scenario = CreateHandlerScenario(employee, new[] { department, parentDepartment });

            var result = await scenario.Handler.Handle(CreateCommand(), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Null(employee.ManagerId);
            Assert.Equal(EmployeeId, department.ManagerId);
        }

        [Fact]
        public async Task Handle_WhenReplacingExistingManager_ShouldRemoveOldRoleAddNewRoleAndCommit()
        {
            var employee = CreateEmployee(id: EmployeeId, departmentId: DepartmentId);
            var department = CreateDepartment(id: DepartmentId, managerId: OldManagerId);
            var scenario = CreateHandlerScenario(employee, new[] { department });
            using var cts = new CancellationTokenSource();

            var result = await scenario.Handler.Handle(CreateCommand(), cts.Token);

            Assert.True(result.Success);

            scenario.UserRoleServiceMock.Verify(
                r => r.RemoveRoleByEmployeeIdAsync(OldManagerId, SystemRoles.DepartmentHead, cts.Token),
                Times.Once());
            scenario.UserRoleServiceMock.Verify(
                r => r.AddRoleByEmployeeIdAsync(EmployeeId, SystemRoles.DepartmentHead, cts.Token),
                Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.CommitTransactionAsync(cts.Token), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenRemovingOldManagerRoleFails_ShouldRollbackAndReturnFailure()
        {
            var employee = CreateEmployee(id: EmployeeId, departmentId: DepartmentId);
            var department = CreateDepartment(id: DepartmentId, managerId: OldManagerId);
            var removeFailure = ApiResponse<bool>.FailureResponse(
                new List<string> { "Role error" },
                "Failed to remove 'DepartmentHead' role.");

            var scenario = CreateHandlerScenario(employee, new[] { department }, removeRoleResult: removeFailure);
            using var cts = new CancellationTokenSource();

            var result = await scenario.Handler.Handle(CreateCommand(), cts.Token);

            Assert.False(result.Success);
            Assert.Equal("Failed to remove 'DepartmentHead' role.", result.Message);
            Assert.Contains("Role error", result.Errors);

            scenario.UnitOfWorkMock.Verify(u => u.RollbackTransactionAsync(cts.Token), Times.Once());
            scenario.UserRoleServiceMock.Verify(
                r => r.AddRoleByEmployeeIdAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Never());
            scenario.UnitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenAddingNewManagerRoleFails_ShouldRollbackAndReturnFailure()
        {
            var employee = CreateEmployee(id: EmployeeId, departmentId: DepartmentId);
            var department = CreateDepartment(id: DepartmentId, managerId: OldManagerId);
            var addFailure = ApiResponse<bool>.FailureResponse(
                new List<string> { "Add role error" },
                "Failed to assign 'DepartmentHead' role.");

            var scenario = CreateHandlerScenario(employee, new[] { department }, addRoleResult: addFailure);
            using var cts = new CancellationTokenSource();

            var result = await scenario.Handler.Handle(CreateCommand(), cts.Token);

            Assert.False(result.Success);
            Assert.Equal("Failed to assign 'DepartmentHead' role.", result.Message);
            Assert.Contains("Add role error", result.Errors);

            scenario.UnitOfWorkMock.Verify(u => u.RollbackTransactionAsync(cts.Token), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        [Fact]
        public async Task Handle_WhenExceptionThrownInsideTransaction_ShouldRollbackAndRethrow()
        {
            var employee = CreateEmployee(id: EmployeeId, departmentId: DepartmentId);
            var department = CreateDepartment(id: DepartmentId, managerId: null);
            var scenario = CreateHandlerScenario(employee, new[] { department });
            using var cts = new CancellationTokenSource();

            scenario.UnitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Database failure"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(CreateCommand(), cts.Token));

            Assert.Equal("Database failure", exception.Message);
            scenario.UnitOfWorkMock.Verify(u => u.RollbackTransactionAsync(cts.Token), Times.Once());
            scenario.UnitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never());
        }

        #endregion

        #region Validator Tests

        [Theory]
        [InlineData(1)]
        [InlineData(42)]
        [InlineData(int.MaxValue)]
        public void Validate_WhenEmployeeIdIsPositive_ShouldPassValidation(int validEmployeeId)
        {
            var validator = new PromoteToDepartmentManagerCommandValidator();
            var command = CreateCommand(validEmployeeId);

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
            var validator = new PromoteToDepartmentManagerCommandValidator();
            var command = CreateCommand(invalidEmployeeId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(PromoteToDepartmentManagerCommand.EmployeeId)
                    && e.ErrorMessage == "Employee ID must be greater than 0.");
        }

        #endregion
    }
}
