using HR.Application.Features.Departments.Commands.CreateDepartment;
using HR.Application.Features.Departments.Services.DepartmentCapacityValidator;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using DepartmentEntity = HR.Domain.Data.Entities.Department;

namespace HR.Tests.Features.Department
{
    public class CreateDepartmentTests
    {
        private const int ParentDepartmentId = 5;
        private const int ManagerId = 10;

        private static (
            CreateDepartmentCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock,
            Mock<IDepartmentCapacityValidator> CapacityCheckerMock
        ) CreateHandlerScenario(ApiResponse<int>? capacityCheckResult = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var capacityCheckerMock = new Mock<IDepartmentCapacityValidator>();

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.AddAsync(It.IsAny<DepartmentEntity>()))
                .Returns(Task.CompletedTask);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync())
                .ReturnsAsync(1);

            if (capacityCheckResult != null)
            {
                capacityCheckerMock
                    .Setup(c => c.ValidateChildCapacityAsync(
                        It.IsAny<int>(),
                        It.IsAny<int>(),
                        It.IsAny<int?>()))
                    .ReturnsAsync(capacityCheckResult);
            }

            var handler = new CreateDepartmentCommandHandler(
                unitOfWorkMock.Object,
                capacityCheckerMock.Object);

            return (handler, unitOfWorkMock, capacityCheckerMock);
        }

        private static (
            DepartmentCapacityValidator Checker,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateCapacityCheckerScenario(
            int parentId,
            DepartmentEntity? parentDepartment,
            IReadOnlyList<DepartmentEntity>? existingChildren = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetByIdAsync(parentId))
                .ReturnsAsync(parentDepartment);

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>()))
                .ReturnsAsync(existingChildren ?? new List<DepartmentEntity>());

            var checker = new DepartmentCapacityValidator(unitOfWorkMock.Object);

            return (checker, unitOfWorkMock);
        }

        private static CreateDepartmentCommand CreateRequest(
            string name = "Engineering",
            string costCenter = "CC-100",
            int headCount = 20,
            int? parentDepartmentId = null,
            int? managerId = ManagerId)
        {
            return new CreateDepartmentCommand
            {
                Name = name,
                CostCenter = costCenter,
                HeadCount = headCount,
                ParentDepartmentId = parentDepartmentId,
                ManagerId = managerId
            };
        }

        private static DepartmentEntity CreateDepartment(int id, int headCount)
        {
            return new DepartmentEntity
            {
                Id = id,
                Name = $"Department {id}",
                CostCenter = $"CC-{id}",
                HeadCount = headCount
            };
        }

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenNoParentDepartment_ShouldCreateDepartmentAndReturnSuccess()
        {
            var scenario = CreateHandlerScenario();
            DepartmentEntity? capturedDepartment = null;

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.AddAsync(It.IsAny<DepartmentEntity>()))
                .Callback<DepartmentEntity>(d => capturedDepartment = d)
                .Returns(Task.CompletedTask);

            var request = CreateRequest(
                name: "Engineering",
                costCenter: "ENG-01",
                headCount: 25,
                parentDepartmentId: null,
                managerId: ManagerId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Department created successfully", result.Message);
            Assert.NotNull(capturedDepartment);
            Assert.Equal(capturedDepartment!.Id, result.Data);
            Assert.Equal("Engineering", capturedDepartment.Name);
            Assert.Equal("ENG-01", capturedDepartment.CostCenter);
            Assert.Equal(25, capturedDepartment.HeadCount);
            Assert.Null(capturedDepartment.ParentDepartmentId);
            Assert.Equal(ManagerId, capturedDepartment.ManagerId);

            scenario.CapacityCheckerMock.Verify(
                c => c.ValidateChildCapacityAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int?>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.AddAsync(It.IsAny<DepartmentEntity>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenOptionalFieldsAreDefaultOrNull_ShouldCreateDepartmentWithDefaults()
        {
            var scenario = CreateHandlerScenario();
            DepartmentEntity? capturedDepartment = null;

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.AddAsync(It.IsAny<DepartmentEntity>()))
                .Callback<DepartmentEntity>(d => capturedDepartment = d)
                .Returns(Task.CompletedTask);

            var request = new CreateDepartmentCommand
            {
                Name = "Operations",
                CostCenter = "OPS-01",
                ParentDepartmentId = null,
                ManagerId = null
            };

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.NotNull(capturedDepartment);
            Assert.Equal("Operations", capturedDepartment!.Name);
            Assert.Equal("OPS-01", capturedDepartment.CostCenter);
            Assert.Equal(0, capturedDepartment.HeadCount);
            Assert.Null(capturedDepartment.ParentDepartmentId);
            Assert.Null(capturedDepartment.ManagerId);

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenParentDepartmentHasSufficientCapacity_ShouldCreateDepartmentAndReturnSuccess()
        {
            var capacityResult = ApiResponse<int>.SuccessResponse(10, "Headcount validation succeeded");
            var scenario = CreateHandlerScenario(capacityResult);
            DepartmentEntity? capturedDepartment = null;

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.AddAsync(It.IsAny<DepartmentEntity>()))
                .Callback<DepartmentEntity>(d => capturedDepartment = d)
                .Returns(Task.CompletedTask);

            var request = CreateRequest(
                name: "Backend Team",
                costCenter: "ENG-BE",
                headCount: 10,
                parentDepartmentId: ParentDepartmentId,
                managerId: ManagerId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("Department created successfully", result.Message);
            Assert.NotNull(capturedDepartment);
            Assert.Equal("Backend Team", capturedDepartment!.Name);
            Assert.Equal("ENG-BE", capturedDepartment.CostCenter);
            Assert.Equal(10, capturedDepartment.HeadCount);
            Assert.Equal(ParentDepartmentId, capturedDepartment.ParentDepartmentId);
            Assert.Equal(ManagerId, capturedDepartment.ManagerId);

            scenario.CapacityCheckerMock.Verify(
                c => c.ValidateChildCapacityAsync(ParentDepartmentId, 10, null),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.AddAsync(It.IsAny<DepartmentEntity>()),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenCapacityValidationFails_ShouldReturnFailureAndNotPersist()
        {
            var failureErrors = new List<string>
            {
                "Cannot set headcount to 50. Available capacity in parent department is 20."
            };
            var capacityResult = ApiResponse<int>.FailureResponse(failureErrors, "Headcount validation failed");
            var scenario = CreateHandlerScenario(capacityResult);

            var request = CreateRequest(
                headCount: 50,
                parentDepartmentId: ParentDepartmentId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Headcount validation failed", result.Message);
            Assert.Equal(failureErrors, result.Errors);

            scenario.CapacityCheckerMock.Verify(
                c => c.ValidateChildCapacityAsync(ParentDepartmentId, 50, null),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.AddAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Never());
        }

        #endregion

        #region Validator Tests

        [Fact]
        public void Validate_WhenCommandIsValidWithAllFields_ShouldPassValidation()
        {
            var validator = new CreateDepartmentCommandValidator();
            var command = CreateRequest(
                name: "Engineering",
                costCenter: "CC-100",
                headCount: 20,
                parentDepartmentId: 2,
                managerId: 1);

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Validate_WhenManagerIdIsNull_ShouldPassValidation()
        {
            var validator = new CreateDepartmentCommandValidator();
            var command = CreateRequest(managerId: null);

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Validate_WhenNameAndCostCenterAreAtMaxLength_ShouldPassValidation()
        {
            var validator = new CreateDepartmentCommandValidator();
            var command = CreateRequest(
                name: new string('A', 100),
                costCenter: new string('C', 30));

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
            var validator = new CreateDepartmentCommandValidator();
            var command = CreateRequest(name: invalidName!);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateDepartmentCommand.Name)
                    && e.ErrorMessage == "Department name is required");
        }

        [Fact]
        public void Validate_WhenNameExceeds100Characters_ShouldFailValidation()
        {
            var validator = new CreateDepartmentCommandValidator();
            var command = CreateRequest(name: new string('A', 101));

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateDepartmentCommand.Name)
                    && e.ErrorMessage == "Department name cannot exceed 100 characters.");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_WhenCostCenterIsNullOrEmptyOrWhitespace_ShouldFailValidation(string? invalidCostCenter)
        {
            var validator = new CreateDepartmentCommandValidator();
            var command = CreateRequest(costCenter: invalidCostCenter!);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateDepartmentCommand.CostCenter)
                    && e.ErrorMessage == "Cost center is required");
        }

        [Fact]
        public void Validate_WhenCostCenterExceeds30Characters_ShouldFailValidation()
        {
            var validator = new CreateDepartmentCommandValidator();
            var command = CreateRequest(costCenter: new string('C', 31));

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateDepartmentCommand.CostCenter)
                    && e.ErrorMessage == "Department cost center cannot exceed 30 characters.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public void Validate_WhenManagerIdIsZeroOrNegative_ShouldFailValidation(int invalidManagerId)
        {
            var validator = new CreateDepartmentCommandValidator();
            var command = CreateRequest(managerId: invalidManagerId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(CreateDepartmentCommand.ManagerId)
                    && e.ErrorMessage == "Manager ID must be greater than 0.");
        }

        [Fact]
        public void Validate_WhenMultipleFieldsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new CreateDepartmentCommandValidator();
            var command = CreateRequest(
                name: "",
                costCenter: "",
                managerId: 0);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateDepartmentCommand.Name));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateDepartmentCommand.CostCenter));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateDepartmentCommand.ManagerId));
        }

        #endregion

        #region Capacity Checker Tests

        [Fact]
        public async Task ValidateChildCapacityAsync_WhenParentDepartmentNotFound_ShouldReturnFailure()
        {
            var scenario = CreateCapacityCheckerScenario(ParentDepartmentId, parentDepartment: null);

            var result = await scenario.Checker.ValidateChildCapacityAsync(ParentDepartmentId, 10);

            Assert.False(result.Success);
            Assert.Equal("Parent department retrieve failed", result.Message);
            Assert.Contains($"Parent department with ID {ParentDepartmentId} not found.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.FindAsync(It.IsAny<Expression<Func<DepartmentEntity, bool>>>()),
                Times.Never());
        }

        [Fact]
        public async Task ValidateChildCapacityAsync_WhenParentHasNoChildrenAndHeadCountFits_ShouldReturnSuccess()
        {
            var parent = CreateDepartment(ParentDepartmentId, headCount: 50);
            var scenario = CreateCapacityCheckerScenario(ParentDepartmentId, parent);

            var result = await scenario.Checker.ValidateChildCapacityAsync(ParentDepartmentId, 20);

            Assert.True(result.Success);
            Assert.Equal(20, result.Data);
            Assert.Equal("Headcount validation succeeded", result.Message);
        }

        [Fact]
        public async Task ValidateChildCapacityAsync_WhenParentHasExistingChildrenAndTotalIsWithinLimit_ShouldReturnSuccess()
        {
            var parent = CreateDepartment(ParentDepartmentId, headCount: 100);
            var children = new List<DepartmentEntity>
            {
                CreateDepartment(11, headCount: 30),
                CreateDepartment(12, headCount: 20)
            };
            var scenario = CreateCapacityCheckerScenario(ParentDepartmentId, parent, children);

            var result = await scenario.Checker.ValidateChildCapacityAsync(ParentDepartmentId, 40);

            Assert.True(result.Success);
            Assert.Equal(40, result.Data);
        }

        [Fact]
        public async Task ValidateChildCapacityAsync_WhenTotalExactlyEqualsParentHeadCount_ShouldReturnSuccess()
        {
            var parent = CreateDepartment(ParentDepartmentId, headCount: 100);
            var children = new List<DepartmentEntity>
            {
                CreateDepartment(11, headCount: 60)
            };
            var scenario = CreateCapacityCheckerScenario(ParentDepartmentId, parent, children);

            var result = await scenario.Checker.ValidateChildCapacityAsync(ParentDepartmentId, 40);

            Assert.True(result.Success);
            Assert.Equal(40, result.Data);
        }

        [Fact]
        public async Task ValidateChildCapacityAsync_WhenParentIsAtFullCapacityAndNewHeadCountIsZero_ShouldReturnSuccess()
        {
            var parent = CreateDepartment(ParentDepartmentId, headCount: 50);
            var children = new List<DepartmentEntity>
            {
                CreateDepartment(11, headCount: 50)
            };
            var scenario = CreateCapacityCheckerScenario(ParentDepartmentId, parent, children);

            var result = await scenario.Checker.ValidateChildCapacityAsync(ParentDepartmentId, 0);

            Assert.True(result.Success);
            Assert.Equal(0, result.Data);
        }

        [Fact]
        public async Task ValidateChildCapacityAsync_WhenNoExistingChildrenAndNewHeadCountExceedsParent_ShouldReturnFailure()
        {
            var parent = CreateDepartment(ParentDepartmentId, headCount: 50);
            var scenario = CreateCapacityCheckerScenario(ParentDepartmentId, parent);

            var result = await scenario.Checker.ValidateChildCapacityAsync(ParentDepartmentId, 51);

            Assert.False(result.Success);
            Assert.Equal("Headcount validation failed", result.Message);
            Assert.Contains("Cannot set headcount to 51. Available capacity in parent department is 50.", result.Errors);
        }

        [Fact]
        public async Task ValidateChildCapacityAsync_WhenExistingChildrenPlusNewHeadCountExceedsParent_ShouldReturnFailure()
        {
            var parent = CreateDepartment(ParentDepartmentId, headCount: 100);
            var children = new List<DepartmentEntity>
            {
                CreateDepartment(11, headCount: 40),
                CreateDepartment(12, headCount: 30)
            };
            var scenario = CreateCapacityCheckerScenario(ParentDepartmentId, parent, children);

            var result = await scenario.Checker.ValidateChildCapacityAsync(ParentDepartmentId, 35);

            Assert.False(result.Success);
            Assert.Equal("Headcount validation failed", result.Message);
            Assert.Contains("Cannot set headcount to 35. Available capacity in parent department is 30.", result.Errors);
        }

        [Fact]
        public async Task ValidateChildCapacityAsync_WhenParentIsAlreadyFullAndNewHeadCountIsPositive_ShouldReturnFailure()
        {
            var parent = CreateDepartment(ParentDepartmentId, headCount: 50);
            var children = new List<DepartmentEntity>
            {
                CreateDepartment(11, headCount: 50)
            };
            var scenario = CreateCapacityCheckerScenario(ParentDepartmentId, parent, children);

            var result = await scenario.Checker.ValidateChildCapacityAsync(ParentDepartmentId, 1);

            Assert.False(result.Success);
            Assert.Contains("Cannot set headcount to 1. Available capacity in parent department is 0.", result.Errors);
        }

        #endregion
    }
}
