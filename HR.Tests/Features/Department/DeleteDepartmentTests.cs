using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Departments.Commands.DeleteDepartment;
using HR.Domain.UnitOfWork;
using Microsoft.EntityFrameworkCore;
using Moq;
using System.Linq.Expressions;
using DepartmentEntity = HR.Domain.Data.Entities.Department;
using EmployeeEntity = HR.Domain.Data.Entities.Employee;

namespace HR.Tests.Features.Department
{
    public class DeleteDepartmentTests
    {
        private const int DepartmentId = 10;
        private const int ParentDepartmentId = 5;
        private const int ManagerId = 20;

        private static (
            DeleteDepartmentCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHandlerScenario(
            DepartmentEntity? existingDepartment,
            IReadOnlyList<DepartmentEntity>? subDepartments = null,
            IReadOnlyList<EmployeeEntity>? employees = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(existingDepartment);

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(subDepartments ?? new List<DepartmentEntity>());

            unitOfWorkMock
                .Setup(u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(employees ?? new List<EmployeeEntity>());

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1);

            var handler = new DeleteDepartmentCommandHandler(unitOfWorkMock.Object);

            return (handler, unitOfWorkMock);
        }

        private static DepartmentEntity CreateDepartment(
            int id,
            int headCount = 20,
            int? parentDepartmentId = null,
            int? managerId = null,
            string name = "Engineering",
            string costCenter = "CC-100")
        {
            return new DepartmentEntity
            {
                Id = id,
                Name = name,
                CostCenter = costCenter,
                HeadCount = headCount,
                ParentDepartmentId = parentDepartmentId,
                ManagerId = managerId
            };
        }

        private static EmployeeEntity CreateEmployee(int id, int departmentId)
        {
            return new EmployeeEntity
            {
                Id = id,
                DepartmentId = departmentId
            };
        }

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenDepartmentExistsWithNoSubDepartmentsOrEmployees_ShouldDeleteDepartmentAndReturnSuccess()
        {
            var existing = CreateDepartment(DepartmentId);
            var scenario = CreateHandlerScenario(existing);
            var request = new DeleteDepartmentCommand(DepartmentId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(DepartmentId, result.Data);
            Assert.Equal($"department with Id: {DepartmentId} deleted successfully", result.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.GetByIdAsync(DepartmentId, CancellationToken.None),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    CancellationToken.None),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    CancellationToken.None),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(existing),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(CancellationToken.None),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenDepartmentHasParentDepartmentAndNoDependencies_ShouldDeleteDepartmentAndReturnSuccess()
        {
            var existing = CreateDepartment(12, parentDepartmentId: ParentDepartmentId);
            var scenario = CreateHandlerScenario(existing);
            var request = new DeleteDepartmentCommand(12);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(12, result.Data);
            Assert.Equal("department with Id: 12 deleted successfully", result.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(existing),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(CancellationToken.None),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenDepartmentHasManagerAssignedAndNoDependencies_ShouldDeleteDepartmentAndReturnSuccess()
        {
            var existing = CreateDepartment(15, managerId: ManagerId);
            var scenario = CreateHandlerScenario(existing);
            var request = new DeleteDepartmentCommand(15);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(15, result.Data);
            Assert.Equal("department with Id: 15 deleted successfully", result.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(existing),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(CancellationToken.None),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenDeletingDepartment_ShouldExecuteOperationsInStrictOrder()
        {
            var existing = CreateDepartment(DepartmentId);
            var callOrder = new List<string>();
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetByIdAsync(DepartmentId, It.IsAny<CancellationToken>()))
                .Callback(() => callOrder.Add("GetByIdAsync"))
                .ReturnsAsync(existing);

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<CancellationToken>()))
                .Callback(() => callOrder.Add("FindSubDepartmentsAsync"))
                .ReturnsAsync(new List<DepartmentEntity>());

            unitOfWorkMock
                .Setup(u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<CancellationToken>()))
                .Callback(() => callOrder.Add("FindEmployeesAsync"))
                .ReturnsAsync(new List<EmployeeEntity>());

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.DeleteAsync(existing))
                .Callback(() => callOrder.Add("DeleteAsync"));

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .Callback(() => callOrder.Add("SaveChangesAsync"))
                .ReturnsAsync(1);

            var handler = new DeleteDepartmentCommandHandler(unitOfWorkMock.Object);

            await handler.Handle(new DeleteDepartmentCommand(DepartmentId), CancellationToken.None);

            Assert.Equal(
                new[]
                {
                    "GetByIdAsync",
                    "FindSubDepartmentsAsync",
                    "FindEmployeesAsync",
                    "DeleteAsync",
                    "SaveChangesAsync"
                },
                callOrder);
        }

        [Fact]
        public async Task Handle_WhenDepartmentNotFound_ShouldThrowNotFoundExceptionAndShortCircuit()
        {
            var scenario = CreateHandlerScenario(existingDepartment: null);
            var request = new DeleteDepartmentCommand(999);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(request, CancellationToken.None));

            Assert.Equal("Department with Id = 999 not Found", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        [InlineData(int.MaxValue)]
        public async Task Handle_WhenDepartmentIdIsNegativeOrBoundaryAndNotFound_ShouldThrowNotFoundException(int id)
        {
            var scenario = CreateHandlerScenario(existingDepartment: null);
            var request = new DeleteDepartmentCommand(id);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(request, CancellationToken.None));

            Assert.Equal($"Department with Id = {id} not Found", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenDepartmentHasSubDepartments_ShouldReturnFailureAndShortCircuit()
        {
            var existing = CreateDepartment(ParentDepartmentId);
            var subDepartments = new List<DepartmentEntity>
            {
                CreateDepartment(11, parentDepartmentId: ParentDepartmentId)
            };
            var scenario = CreateHandlerScenario(existing, subDepartments: subDepartments);
            var request = new DeleteDepartmentCommand(ParentDepartmentId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Delete department failed", result.Message);
            Assert.Contains("Cannot delete department because it has sub-departments.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenDepartmentHasAssignedEmployees_ShouldReturnFailureAndNotDelete()
        {
            var existing = CreateDepartment(DepartmentId);
            var employees = new List<EmployeeEntity>
            {
                CreateEmployee(1, DepartmentId)
            };
            var scenario = CreateHandlerScenario(existing, employees: employees);
            var request = new DeleteDepartmentCommand(DepartmentId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Delete department failed", result.Message);
            Assert.Contains("Cannot delete department because it has assigned employees.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenDepartmentHasBothSubDepartmentsAndEmployees_ShouldFailOnSubDepartmentsFirstAndShortCircuit()
        {
            var existing = CreateDepartment(ParentDepartmentId);
            var subDepartments = new List<DepartmentEntity>
            {
                CreateDepartment(11, parentDepartmentId: ParentDepartmentId)
            };
            var employees = new List<EmployeeEntity>
            {
                CreateEmployee(1, ParentDepartmentId)
            };
            var scenario = CreateHandlerScenario(existing, subDepartments: subDepartments, employees: employees);
            var request = new DeleteDepartmentCommand(ParentDepartmentId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Delete department failed", result.Message);
            Assert.Contains("Cannot delete department because it has sub-departments.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_ShouldQueryOnlyDirectSubDepartmentsOfTargetDepartment()
        {
            Expression<Func<DepartmentEntity, bool>>? capturedPredicate = null;
            var existing = CreateDepartment(DepartmentId);
            var scenario = CreateHandlerScenario(existing);

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<CancellationToken>()))
                .Callback<Expression<Func<DepartmentEntity, bool>>, CancellationToken>((expr, _) => capturedPredicate = expr)
                .ReturnsAsync(new List<DepartmentEntity>());

            await scenario.Handler.Handle(new DeleteDepartmentCommand(DepartmentId), CancellationToken.None);

            Assert.NotNull(capturedPredicate);
            var predicate = capturedPredicate!.Compile();

            Assert.True(predicate(CreateDepartment(11, parentDepartmentId: DepartmentId)));
            Assert.False(predicate(CreateDepartment(12, parentDepartmentId: null)));
            Assert.False(predicate(CreateDepartment(13, parentDepartmentId: 99)));
        }

        [Fact]
        public async Task Handle_ShouldQueryOnlyEmployeesAssignedToTargetDepartment()
        {
            Expression<Func<EmployeeEntity, bool>>? capturedPredicate = null;
            var existing = CreateDepartment(DepartmentId);
            var scenario = CreateHandlerScenario(existing);

            scenario.UnitOfWorkMock
                .Setup(u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<CancellationToken>()))
                .Callback<Expression<Func<EmployeeEntity, bool>>, CancellationToken>((expr, _) => capturedPredicate = expr)
                .ReturnsAsync(new List<EmployeeEntity>());

            await scenario.Handler.Handle(new DeleteDepartmentCommand(DepartmentId), CancellationToken.None);

            Assert.NotNull(capturedPredicate);
            var predicate = capturedPredicate!.Compile();

            Assert.True(predicate(CreateEmployee(1, DepartmentId)));
            Assert.False(predicate(CreateEmployee(2, 99)));
        }

        [Fact]
        public async Task Handle_WhenGetByIdThrowsException_ShouldPropagateExceptionAndNotProceed()
        {
            var scenario = CreateHandlerScenario(existingDepartment: null);

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetByIdAsync(DepartmentId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Database connection failed"));

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => scenario.Handler.Handle(new DeleteDepartmentCommand(DepartmentId), CancellationToken.None));

            Assert.Equal("Database connection failed", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenSaveChangesThrowsDbUpdateException_ShouldPropagateException()
        {
            var existing = CreateDepartment(DepartmentId);
            var scenario = CreateHandlerScenario(existing);

            scenario.UnitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new DbUpdateException("FK constraint violation"));

            var exception = await Assert.ThrowsAsync<DbUpdateException>(
                () => scenario.Handler.Handle(new DeleteDepartmentCommand(DepartmentId), CancellationToken.None));

            Assert.Equal("FK constraint violation", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(existing),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenSaveChangesThrowsDbUpdateConcurrencyException_ShouldPropagateException()
        {
            var existing = CreateDepartment(DepartmentId);
            var scenario = CreateHandlerScenario(existing);

            scenario.UnitOfWorkMock
                .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new DbUpdateConcurrencyException("Concurrency conflict"));

            var exception = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
                () => scenario.Handler.Handle(new DeleteDepartmentCommand(DepartmentId), CancellationToken.None));

            Assert.Equal("Concurrency conflict", exception.Message);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(existing),
                Times.Once());
        }

        [Fact]
        public async Task Handle_ShouldForwardCancellationTokenToAllAsyncCalls()
        {
            using var cts = new CancellationTokenSource();
            var token = cts.Token;
            var existing = CreateDepartment(DepartmentId);
            var scenario = CreateHandlerScenario(existing);

            await scenario.Handler.Handle(new DeleteDepartmentCommand(DepartmentId), token);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.GetByIdAsync(DepartmentId, token),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    token),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    token),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(token),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenCancelledDuringGetById_ShouldThrowOperationCanceledExceptionAndAbort()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var scenario = CreateHandlerScenario(existingDepartment: null);

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetByIdAsync(DepartmentId, cts.Token))
                .ThrowsAsync(new OperationCanceledException(cts.Token));

            await Assert.ThrowsAsync<OperationCanceledException>(
                () => scenario.Handler.Handle(new DeleteDepartmentCommand(DepartmentId), cts.Token));

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenCancelledDuringSubDepartmentsCheck_ShouldThrowOperationCanceledExceptionAndAbort()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var existing = CreateDepartment(DepartmentId);
            var scenario = CreateHandlerScenario(existing);

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    cts.Token))
                .ThrowsAsync(new OperationCanceledException(cts.Token));

            await Assert.ThrowsAsync<OperationCanceledException>(
                () => scenario.Handler.Handle(new DeleteDepartmentCommand(DepartmentId), cts.Token));

            scenario.UnitOfWorkMock.Verify(
                u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenCancelledDuringEmployeesCheck_ShouldThrowOperationCanceledExceptionAndAbort()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var existing = CreateDepartment(DepartmentId);
            var scenario = CreateHandlerScenario(existing);

            scenario.UnitOfWorkMock
                .Setup(u => u._EmployeeRepository.FindAsync(
                    It.IsAny<Expression<Func<EmployeeEntity, bool>>>(),
                    cts.Token))
                .ThrowsAsync(new OperationCanceledException(cts.Token));

            await Assert.ThrowsAsync<OperationCanceledException>(
                () => scenario.Handler.Handle(new DeleteDepartmentCommand(DepartmentId), cts.Token));

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenCancelledDuringSaveChanges_ShouldThrowOperationCanceledException()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var existing = CreateDepartment(DepartmentId);
            var scenario = CreateHandlerScenario(existing);

            scenario.UnitOfWorkMock
                .Setup(u => u.SaveChangesAsync(cts.Token))
                .ThrowsAsync(new OperationCanceledException(cts.Token));

            await Assert.ThrowsAsync<OperationCanceledException>(
                () => scenario.Handler.Handle(new DeleteDepartmentCommand(DepartmentId), cts.Token));

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.DeleteAsync(existing),
                Times.Once());
        }

        [Fact]
        public void Command_WhenConstructed_ShouldPreserveDepartmentId()
        {
            var command = new DeleteDepartmentCommand(42);

            Assert.Equal(42, command.Id);
        }

        #endregion

        #region Validator Tests

        [Theory]
        [InlineData(1)]
        [InlineData(10)]
        [InlineData(100)]
        [InlineData(int.MaxValue)]
        public void Validate_WhenIdIsPositive_ShouldPassValidation(int validId)
        {
            var validator = new DeleteDepartmentCommandValidator();
            var command = new DeleteDepartmentCommand(validId);

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Validate_WhenIdIsZero_ShouldFailValidation()
        {
            var validator = new DeleteDepartmentCommandValidator();
            var command = new DeleteDepartmentCommand(0);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(DeleteDepartmentCommand.Id)
                    && e.ErrorMessage == "Department id cannot be 0 or less.");
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(-50)]
        [InlineData(int.MinValue)]
        public void Validate_WhenIdIsNegative_ShouldFailValidation(int invalidId)
        {
            var validator = new DeleteDepartmentCommandValidator();
            var command = new DeleteDepartmentCommand(invalidId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(DeleteDepartmentCommand.Id)
                    && e.ErrorMessage == "Department id cannot be 0 or less.");
        }

        #endregion
    }
}
