using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Features.Departments.Commands.UpdateDepartment;
using HR.Application.Features.Departments.Services.DepartmentCapacityValidator;
using HR.Application.Features.Departments.Services.DepartmentHierarchyValidator;
using HR.Application.Shared;
using HR.Domain.UnitOfWork;
using Moq;
using System.Linq.Expressions;
using DepartmentEntity = HR.Domain.Data.Entities.Department;

namespace HR.Tests.Features.Department
{
    public class UpdateDepartmentTests
    {
        private const int DepartmentId = 10;
        private const int ParentDepartmentId = 5;
        private const int ManagerId = 20;

        private static (
            UpdateDepartmentCommandHandler Handler,
            Mock<IUnitOfWork> UnitOfWorkMock,
            Mock<IDepartmentCapacityValidator> CapacityValidatorMock,
            Mock<IDepartmentHierarchyValidator> HierarchyValidatorMock
        ) CreateHandlerScenario(
            DepartmentEntity? existingDepartment,
            ApiResponse<int>? cycleResult = null,
            ApiResponse<int>? childCapacityResult = null,
            ApiResponse<int>? parentCapacityResult = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var capacityValidatorMock = new Mock<IDepartmentCapacityValidator>();
            var hierarchyValidatorMock = new Mock<IDepartmentHierarchyValidator>();

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetByIdAsync(It.IsAny<int>()))
                .ReturnsAsync(existingDepartment);

            unitOfWorkMock
                .Setup(u => u.SaveChangesAsync())
                .ReturnsAsync(1);

            hierarchyValidatorMock
                .Setup(h => h.ValidateNoCycleAsync(It.IsAny<int>(), It.IsAny<int>()))
                .ReturnsAsync(cycleResult ?? ApiResponse<int>.SuccessResponse(ParentDepartmentId, "Hierarchy validation succeeded"));

            capacityValidatorMock
                .Setup(c => c.ValidateChildCapacityAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int?>()))
                .ReturnsAsync(childCapacityResult ?? ApiResponse<int>.SuccessResponse(20, "Headcount validation succeeded"));

            capacityValidatorMock
                .Setup(c => c.ValidateParentCapacityAsync(It.IsAny<int>(), It.IsAny<int>()))
                .ReturnsAsync(parentCapacityResult ?? ApiResponse<int>.SuccessResponse(20, "Headcount validation succeeded"));

            var handler = new UpdateDepartmentCommandHandler(
                unitOfWorkMock.Object,
                capacityValidatorMock.Object,
                hierarchyValidatorMock.Object);

            return (handler, unitOfWorkMock, capacityValidatorMock, hierarchyValidatorMock);
        }

        private static (
            DepartmentCapacityValidator Validator,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateCapacityValidatorScenario(
            int? parentId = null,
            DepartmentEntity? parentDepartment = null,
            IReadOnlyList<DepartmentEntity>? existingChildren = null)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();

            if (parentId.HasValue)
            {
                unitOfWorkMock
                    .Setup(u => u._DepartmentRepository.GetByIdAsync(parentId.Value))
                    .ReturnsAsync(parentDepartment);
            }

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>()))
                .ReturnsAsync(existingChildren ?? new List<DepartmentEntity>());

            var validator = new DepartmentCapacityValidator(unitOfWorkMock.Object);

            return (validator, unitOfWorkMock);
        }

        private static (
            DepartmentHierarchyValidator Validator,
            Mock<IUnitOfWork> UnitOfWorkMock
        ) CreateHierarchyValidatorScenario(params DepartmentEntity[] departments)
        {
            var unitOfWorkMock = new Mock<IUnitOfWork>();
            var lookup = departments.ToDictionary(d => d.Id);

            unitOfWorkMock
                .Setup(u => u._DepartmentRepository.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int id, CancellationToken _) => lookup.TryGetValue(id, out var dept) ? dept : null);

            var validator = new DepartmentHierarchyValidator(unitOfWorkMock.Object);

            return (validator, unitOfWorkMock);
        }

        private static UpdateDepartmentCommand CreateRequest(
            int id = DepartmentId,
            string name = "Engineering",
            string costCenter = "CC-100",
            int headCount = 20,
            int? parentDepartmentId = null,
            int? managerId = ManagerId)
        {
            return new UpdateDepartmentCommand
            {
                Id = id,
                Name = name,
                CostCenter = costCenter,
                HeadCount = headCount,
                ParentDepartmentId = parentDepartmentId,
                ManagerId = managerId
            };
        }

        private static DepartmentEntity CreateDepartment(
            int id,
            int headCount = 30,
            int? parentDepartmentId = null,
            int? managerId = null,
            string name = "Old Department",
            string costCenter = "OLD-01")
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

        #region Command Handler Tests

        [Fact]
        public async Task Handle_WhenDepartmentNotFound_ShouldThrowNotFoundException()
        {
            var scenario = CreateHandlerScenario(existingDepartment: null);
            var request = CreateRequest(id: 999);

            var exception = await Assert.ThrowsAsync<NotFoundException>(
                () => scenario.Handler.Handle(request, CancellationToken.None));

            Assert.Equal("Department With Id = 999 is not Found", exception.Message);

            scenario.HierarchyValidatorMock.Verify(
                h => h.ValidateNoCycleAsync(It.IsAny<int>(), It.IsAny<int>()),
                Times.Never());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateChildCapacityAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int?>()),
                Times.Never());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateParentCapacityAsync(It.IsAny<int>(), It.IsAny<int>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.UpdateAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenNoParentDepartmentAndParentCapacityValid_ShouldUpdateDepartmentAndReturnSuccess()
        {
            var existing = CreateDepartment(DepartmentId, headCount: 15, parentDepartmentId: 2, managerId: 1);
            var scenario = CreateHandlerScenario(existing);

            var request = CreateRequest(
                id: DepartmentId,
                name: "Platform Engineering",
                costCenter: "ENG-02",
                headCount: 40,
                parentDepartmentId: null,
                managerId: ManagerId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(DepartmentId, result.Data);
            Assert.Equal($"Department with Id: {DepartmentId} successfully updated", result.Message);

            Assert.Equal("Platform Engineering", existing.Name);
            Assert.Equal("ENG-02", existing.CostCenter);
            Assert.Equal(40, existing.HeadCount);
            Assert.Null(existing.ParentDepartmentId);
            Assert.Equal(ManagerId, existing.ManagerId);

            scenario.HierarchyValidatorMock.Verify(
                h => h.ValidateNoCycleAsync(It.IsAny<int>(), It.IsAny<int>()),
                Times.Never());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateChildCapacityAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int?>()),
                Times.Never());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateParentCapacityAsync(DepartmentId, 40),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.UpdateAsync(existing),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenOptionalFieldsAreClearedToNull_ShouldUpdateDepartmentWithNullOptionalFields()
        {
            var existing = CreateDepartment(
                DepartmentId,
                headCount: 25,
                parentDepartmentId: ParentDepartmentId,
                managerId: ManagerId);
            var scenario = CreateHandlerScenario(existing);

            var request = CreateRequest(
                id: DepartmentId,
                name: "Operations",
                costCenter: "OPS-01",
                headCount: 25,
                parentDepartmentId: null,
                managerId: null);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Null(existing.ParentDepartmentId);
            Assert.Null(existing.ManagerId);

            scenario.HierarchyValidatorMock.Verify(
                h => h.ValidateNoCycleAsync(It.IsAny<int>(), It.IsAny<int>()),
                Times.Never());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateChildCapacityAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int?>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.UpdateAsync(existing),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenHierarchyAndCapacityValidationsPass_ShouldUpdateDepartmentAndReturnSuccess()
        {
            var existing = CreateDepartment(DepartmentId, headCount: 10);
            var scenario = CreateHandlerScenario(existing);

            var request = CreateRequest(
                id: DepartmentId,
                name: "Backend Team",
                costCenter: "ENG-BE",
                headCount: 20,
                parentDepartmentId: ParentDepartmentId,
                managerId: ManagerId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal(DepartmentId, result.Data);
            Assert.Equal($"Department with Id: {DepartmentId} successfully updated", result.Message);

            Assert.Equal("Backend Team", existing.Name);
            Assert.Equal("ENG-BE", existing.CostCenter);
            Assert.Equal(20, existing.HeadCount);
            Assert.Equal(ParentDepartmentId, existing.ParentDepartmentId);
            Assert.Equal(ManagerId, existing.ManagerId);

            scenario.HierarchyValidatorMock.Verify(
                h => h.ValidateNoCycleAsync(DepartmentId, ParentDepartmentId),
                Times.Once());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateChildCapacityAsync(ParentDepartmentId, 20, DepartmentId),
                Times.Once());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateParentCapacityAsync(DepartmentId, 20),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.UpdateAsync(existing),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Once());
        }

        [Fact]
        public async Task Handle_WhenHierarchyCycleValidationFails_ShouldReturnFailureAndShortCircuit()
        {
            var existing = CreateDepartment(DepartmentId, name: "Old Name", costCenter: "OLD-01", headCount: 15);
            var cycleErrors = new List<string>
            {
                "Invalid parent department: this change would create a circular hierarchy."
            };
            var cycleFailure = ApiResponse<int>.FailureResponse(cycleErrors, "Hierarchy validation failed");

            var scenario = CreateHandlerScenario(existing, cycleResult: cycleFailure);
            var request = CreateRequest(
                id: DepartmentId,
                name: "New Name",
                headCount: 20,
                parentDepartmentId: ParentDepartmentId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Hierarchy validation failed", result.Message);
            Assert.Equal(cycleErrors, result.Errors);
            Assert.Equal("Old Name", existing.Name);

            scenario.HierarchyValidatorMock.Verify(
                h => h.ValidateNoCycleAsync(DepartmentId, ParentDepartmentId),
                Times.Once());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateChildCapacityAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int?>()),
                Times.Never());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateParentCapacityAsync(It.IsAny<int>(), It.IsAny<int>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.UpdateAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenChildCapacityValidationFails_ShouldReturnFailureAndShortCircuit()
        {
            var existing = CreateDepartment(DepartmentId, name: "Old Name", headCount: 15);
            var childErrors = new List<string>
            {
                "Cannot set headcount to 100. Available capacity in parent department is 20."
            };
            var childFailure = ApiResponse<int>.FailureResponse(childErrors, "Headcount validation failed");

            var scenario = CreateHandlerScenario(existing, childCapacityResult: childFailure);
            var request = CreateRequest(
                id: DepartmentId,
                name: "New Name",
                headCount: 100,
                parentDepartmentId: ParentDepartmentId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Headcount validation failed", result.Message);
            Assert.Equal(childErrors, result.Errors);
            Assert.Equal("Old Name", existing.Name);

            scenario.HierarchyValidatorMock.Verify(
                h => h.ValidateNoCycleAsync(DepartmentId, ParentDepartmentId),
                Times.Once());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateChildCapacityAsync(ParentDepartmentId, 100, DepartmentId),
                Times.Once());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateParentCapacityAsync(It.IsAny<int>(), It.IsAny<int>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.UpdateAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenParentCapacityValidationFailsForRootDepartment_ShouldReturnFailureAndNotPersist()
        {
            var existing = CreateDepartment(DepartmentId, name: "Old Name", headCount: 50);
            var parentErrors = new List<string>
            {
                "Cannot reduce headcount to 10. Child departments already consume 30 spots."
            };
            var parentFailure = ApiResponse<int>.FailureResponse(parentErrors, "Headcount validation failed");

            var scenario = CreateHandlerScenario(existing, parentCapacityResult: parentFailure);
            var request = CreateRequest(
                id: DepartmentId,
                name: "New Name",
                headCount: 10,
                parentDepartmentId: null);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Headcount validation failed", result.Message);
            Assert.Equal(parentErrors, result.Errors);
            Assert.Equal("Old Name", existing.Name);

            scenario.HierarchyValidatorMock.Verify(
                h => h.ValidateNoCycleAsync(It.IsAny<int>(), It.IsAny<int>()),
                Times.Never());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateChildCapacityAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int?>()),
                Times.Never());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateParentCapacityAsync(DepartmentId, 10),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.UpdateAsync(It.IsAny<DepartmentEntity>()),
                Times.Never());

            scenario.UnitOfWorkMock.Verify(
                u => u.SaveChangesAsync(),
                Times.Never());
        }

        [Fact]
        public async Task Handle_WhenHierarchyAndChildCapacityPassButParentCapacityFails_ShouldReturnFailureAndNotPersist()
        {
            var existing = CreateDepartment(DepartmentId, name: "Old Name", headCount: 50);
            var parentErrors = new List<string>
            {
                "Cannot reduce headcount to 10. Child departments already consume 25 spots."
            };
            var parentFailure = ApiResponse<int>.FailureResponse(parentErrors, "Headcount validation failed");

            var scenario = CreateHandlerScenario(existing, parentCapacityResult: parentFailure);
            var request = CreateRequest(
                id: DepartmentId,
                name: "New Name",
                headCount: 10,
                parentDepartmentId: ParentDepartmentId);

            var result = await scenario.Handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);
            Assert.Equal("Headcount validation failed", result.Message);
            Assert.Equal(parentErrors, result.Errors);
            Assert.Equal("Old Name", existing.Name);

            scenario.HierarchyValidatorMock.Verify(
                h => h.ValidateNoCycleAsync(DepartmentId, ParentDepartmentId),
                Times.Once());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateChildCapacityAsync(ParentDepartmentId, 10, DepartmentId),
                Times.Once());

            scenario.CapacityValidatorMock.Verify(
                c => c.ValidateParentCapacityAsync(DepartmentId, 10),
                Times.Once());

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.UpdateAsync(It.IsAny<DepartmentEntity>()),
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
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(
                id: 1,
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
        public void Validate_WhenOptionalFieldsAreNullAndHeadCountIsZero_ShouldPassValidation()
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(
                id: 1,
                headCount: 0,
                parentDepartmentId: null,
                managerId: null);

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Validate_WhenNameAndCostCenterAreAtMaxLength_ShouldPassValidation()
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(
                name: new string('A', 100),
                costCenter: new string('C', 30));

            var result = validator.Validate(command);

            Assert.True(result.IsValid);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Validate_WhenIdIsZero_ShouldFailValidation()
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(id: 0);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateDepartmentCommand.Id)
                    && e.ErrorMessage == "Department id cannot be 0.");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_WhenNameIsNullOrEmptyOrWhitespace_ShouldFailValidation(string? invalidName)
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(name: invalidName!);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateDepartmentCommand.Name)
                    && e.ErrorMessage == "Department name is required");
        }

        [Fact]
        public void Validate_WhenNameExceeds100Characters_ShouldFailValidation()
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(name: new string('A', 101));

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateDepartmentCommand.Name)
                    && e.ErrorMessage == "Department name cannot exceed 100 characters.");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_WhenCostCenterIsNullOrEmptyOrWhitespace_ShouldFailValidation(string? invalidCostCenter)
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(costCenter: invalidCostCenter!);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateDepartmentCommand.CostCenter)
                    && e.ErrorMessage == "Cost center is required");
        }

        [Fact]
        public void Validate_WhenCostCenterExceeds30Characters_ShouldFailValidation()
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(costCenter: new string('C', 31));

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateDepartmentCommand.CostCenter)
                    && e.ErrorMessage == "Department cost center cannot exceed 30 characters.");
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(-50)]
        public void Validate_WhenHeadCountIsNegative_ShouldFailValidation(int invalidHeadCount)
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(headCount: invalidHeadCount);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateDepartmentCommand.HeadCount)
                    && e.ErrorMessage == "Department headcount cannot be less than 0.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-100)]
        public void Validate_WhenManagerIdIsZeroOrNegative_ShouldFailValidation(int invalidManagerId)
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(managerId: invalidManagerId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateDepartmentCommand.ManagerId)
                    && e.ErrorMessage == "Manager ID must be greater than 0.");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-50)]
        public void Validate_WhenParentDepartmentIdIsZeroOrNegative_ShouldFailValidation(int invalidParentId)
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(id: DepartmentId, parentDepartmentId: invalidParentId);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateDepartmentCommand.ParentDepartmentId)
                    && e.ErrorMessage == "Parent department ID must be greater than 0.");
        }

        [Fact]
        public void Validate_WhenParentDepartmentIdEqualsId_ShouldFailValidation()
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(id: 5, parentDepartmentId: 5);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(
                result.Errors,
                e => e.PropertyName == nameof(UpdateDepartmentCommand.ParentDepartmentId)
                    && e.ErrorMessage == "A department cannot be its own parent.");
        }

        [Fact]
        public void Validate_WhenMultipleFieldsAreInvalid_ShouldReturnAllErrors()
        {
            var validator = new UpdateDepartmentCommandValidator();
            var command = CreateRequest(
                id: 0,
                name: "",
                costCenter: "",
                headCount: -1,
                parentDepartmentId: 0,
                managerId: 0);

            var result = validator.Validate(command);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateDepartmentCommand.Id));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateDepartmentCommand.Name));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateDepartmentCommand.CostCenter));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateDepartmentCommand.HeadCount));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateDepartmentCommand.ManagerId));
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateDepartmentCommand.ParentDepartmentId));
        }

        #endregion

        #region Capacity Validator Tests

        [Fact]
        public async Task ValidateParentCapacityAsync_WhenDepartmentHasNoChildren_ShouldReturnSuccess()
        {
            var scenario = CreateCapacityValidatorScenario();

            var result = await scenario.Validator.ValidateParentCapacityAsync(DepartmentId, 10);

            Assert.True(result.Success);
            Assert.Equal(10, result.Data);
            Assert.Equal("Headcount validation succeeded", result.Message);
        }

        [Fact]
        public async Task ValidateParentCapacityAsync_WhenNewHeadCountExceedsChildrenTotal_ShouldReturnSuccess()
        {
            var children = new List<DepartmentEntity>
            {
                CreateDepartment(11, headCount: 20),
                CreateDepartment(12, headCount: 15)
            };
            var scenario = CreateCapacityValidatorScenario(existingChildren: children);

            var result = await scenario.Validator.ValidateParentCapacityAsync(DepartmentId, 50);

            Assert.True(result.Success);
            Assert.Equal(50, result.Data);
            Assert.Equal("Headcount validation succeeded", result.Message);
        }

        [Fact]
        public async Task ValidateParentCapacityAsync_WhenNewHeadCountExactlyEqualsChildrenTotal_ShouldReturnSuccess()
        {
            var children = new List<DepartmentEntity>
            {
                CreateDepartment(11, headCount: 20),
                CreateDepartment(12, headCount: 15)
            };
            var scenario = CreateCapacityValidatorScenario(existingChildren: children);

            var result = await scenario.Validator.ValidateParentCapacityAsync(DepartmentId, 35);

            Assert.True(result.Success);
            Assert.Equal(35, result.Data);
        }

        [Fact]
        public async Task ValidateParentCapacityAsync_WhenNewHeadCountIsLessThanChildrenTotal_ShouldReturnFailure()
        {
            var children = new List<DepartmentEntity>
            {
                CreateDepartment(11, headCount: 20),
                CreateDepartment(12, headCount: 15)
            };
            var scenario = CreateCapacityValidatorScenario(existingChildren: children);

            var result = await scenario.Validator.ValidateParentCapacityAsync(DepartmentId, 34);

            Assert.False(result.Success);
            Assert.Equal("Headcount validation failed", result.Message);
            Assert.Contains("Cannot reduce headcount to 34. Child departments already consume 35 spots.", result.Errors);
        }

        [Fact]
        public async Task ValidateParentCapacityAsync_ShouldQueryOnlyDirectChildrenOfDepartment()
        {
            Expression<Func<DepartmentEntity, bool>>? capturedPredicate = null;
            var scenario = CreateCapacityValidatorScenario();

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<CancellationToken>()))
                .Callback<Expression<Func<DepartmentEntity, bool>>, CancellationToken>((expr, _) => capturedPredicate = expr)
                .ReturnsAsync(new List<DepartmentEntity>());

            await scenario.Validator.ValidateParentCapacityAsync(DepartmentId, 50);

            Assert.NotNull(capturedPredicate);
            var predicate = capturedPredicate!.Compile();

            Assert.True(predicate(CreateDepartment(11, parentDepartmentId: DepartmentId)));
            Assert.False(predicate(CreateDepartment(12, parentDepartmentId: 99)));
            Assert.False(predicate(CreateDepartment(13, parentDepartmentId: null)));
        }

        [Fact]
        public async Task ValidateChildCapacityAsync_WhenCurrentDepartmentIdProvided_ShouldExcludeCurrentDepartmentFromQuery()
        {
            var parent = CreateDepartment(ParentDepartmentId, headCount: 100);
            Expression<Func<DepartmentEntity, bool>>? capturedPredicate = null;
            var scenario = CreateCapacityValidatorScenario(ParentDepartmentId, parent);

            scenario.UnitOfWorkMock
                .Setup(u => u._DepartmentRepository.FindAsync(
                    It.IsAny<Expression<Func<DepartmentEntity, bool>>>(),
                    It.IsAny<CancellationToken>()))
                .Callback<Expression<Func<DepartmentEntity, bool>>, CancellationToken>((expr, _) => capturedPredicate = expr)
                .ReturnsAsync(new List<DepartmentEntity>());

            await scenario.Validator.ValidateChildCapacityAsync(ParentDepartmentId, 40, currentDepartmentId: DepartmentId);

            Assert.NotNull(capturedPredicate);
            var predicate = capturedPredicate!.Compile();

            Assert.True(predicate(CreateDepartment(11, parentDepartmentId: ParentDepartmentId)));
            Assert.False(predicate(CreateDepartment(DepartmentId, parentDepartmentId: ParentDepartmentId)));
            Assert.False(predicate(CreateDepartment(11, parentDepartmentId: 6)));
        }

        [Fact]
        public async Task ValidateChildCapacityAsync_WhenUpdatingDepartmentHeadCountWithinParentCapacity_ShouldReturnSuccess()
        {
            var parent = CreateDepartment(ParentDepartmentId, headCount: 100);
            var otherSiblings = new List<DepartmentEntity>
            {
                CreateDepartment(11, headCount: 60, parentDepartmentId: ParentDepartmentId)
            };
            var scenario = CreateCapacityValidatorScenario(ParentDepartmentId, parent, otherSiblings);

            var result = await scenario.Validator.ValidateChildCapacityAsync(ParentDepartmentId, 40, currentDepartmentId: DepartmentId);

            Assert.True(result.Success);
            Assert.Equal(40, result.Data);
        }

        [Fact]
        public async Task ValidateChildCapacityAsync_WhenUpdatingDepartmentHeadCountExceedsParentCapacity_ShouldReturnFailure()
        {
            var parent = CreateDepartment(ParentDepartmentId, headCount: 100);
            var otherSiblings = new List<DepartmentEntity>
            {
                CreateDepartment(11, headCount: 60, parentDepartmentId: ParentDepartmentId)
            };
            var scenario = CreateCapacityValidatorScenario(ParentDepartmentId, parent, otherSiblings);

            var result = await scenario.Validator.ValidateChildCapacityAsync(ParentDepartmentId, 45, currentDepartmentId: DepartmentId);

            Assert.False(result.Success);
            Assert.Equal("Headcount validation failed", result.Message);
            Assert.Contains("Cannot set headcount to 45. Available capacity in parent department is 40.", result.Errors);
        }

        #endregion

        #region Hierarchy Validator Tests

        [Fact]
        public async Task ValidateNoCycleAsync_WhenDepartmentIsItsOwnParent_ShouldReturnFailureWithoutQueryingDb()
        {
            var scenario = CreateHierarchyValidatorScenario();

            var result = await scenario.Validator.ValidateNoCycleAsync(departmentId: 5, newParentId: 5);

            Assert.False(result.Success);
            Assert.Equal("Hierarchy validation failed", result.Message);
            Assert.Contains("A department cannot be its own parent.", result.Errors);

            scenario.UnitOfWorkMock.Verify(
                u => u._DepartmentRepository.GetByIdAsync(It.IsAny<int>()),
                Times.Never());
        }

        [Fact]
        public async Task ValidateNoCycleAsync_WhenDirectTwoNodeCycleDetected_ShouldReturnFailure()
        {
            var deptA = CreateDepartment(1, parentDepartmentId: null);
            var deptB = CreateDepartment(2, parentDepartmentId: 1);
            var scenario = CreateHierarchyValidatorScenario(deptA, deptB);

            var result = await scenario.Validator.ValidateNoCycleAsync(departmentId: 1, newParentId: 2);

            Assert.False(result.Success);
            Assert.Equal("Hierarchy validation failed", result.Message);
            Assert.Contains("Invalid parent department: this change would create a circular hierarchy.", result.Errors);
        }

        [Fact]
        public async Task ValidateNoCycleAsync_WhenDeepMultiLevelCycleDetected_ShouldReturnFailure()
        {
            var deptA = CreateDepartment(1, parentDepartmentId: null);
            var deptB = CreateDepartment(2, parentDepartmentId: 1);
            var deptC = CreateDepartment(3, parentDepartmentId: 2);
            var scenario = CreateHierarchyValidatorScenario(deptA, deptB, deptC);

            var result = await scenario.Validator.ValidateNoCycleAsync(departmentId: 1, newParentId: 3);

            Assert.False(result.Success);
            Assert.Equal("Hierarchy validation failed", result.Message);
            Assert.Contains("Invalid parent department: this change would create a circular hierarchy.", result.Errors);
        }

        [Fact]
        public async Task ValidateNoCycleAsync_WhenPreExistingCycleExistsInDatabase_ShouldTerminateAndReturnFailure()
        {
            var deptX = CreateDepartment(10, parentDepartmentId: 11);
            var deptY = CreateDepartment(11, parentDepartmentId: 10);
            var scenario = CreateHierarchyValidatorScenario(deptX, deptY);

            var result = await scenario.Validator.ValidateNoCycleAsync(departmentId: 1, newParentId: 10);

            Assert.False(result.Success);
            Assert.Equal("Hierarchy validation failed", result.Message);
            Assert.Contains("Invalid parent department: this change would create a circular hierarchy.", result.Errors);
        }

        [Fact]
        public async Task ValidateNoCycleAsync_WhenNewParentIsRootDepartment_ShouldReturnSuccess()
        {
            var root = CreateDepartment(5, parentDepartmentId: null);
            var scenario = CreateHierarchyValidatorScenario(root);

            var result = await scenario.Validator.ValidateNoCycleAsync(departmentId: 10, newParentId: 5);

            Assert.True(result.Success);
            Assert.Equal(5, result.Data);
            Assert.Equal("Hierarchy validation succeeded", result.Message);
        }

        [Fact]
        public async Task ValidateNoCycleAsync_WhenNewParentIsInSeparateMultiLevelBranch_ShouldReturnSuccess()
        {
            var root = CreateDepartment(1, parentDepartmentId: null);
            var branch = CreateDepartment(2, parentDepartmentId: 1);
            var target = CreateDepartment(3, parentDepartmentId: 2);
            var scenario = CreateHierarchyValidatorScenario(root, branch, target);

            var result = await scenario.Validator.ValidateNoCycleAsync(departmentId: 10, newParentId: 3);

            Assert.True(result.Success);
            Assert.Equal(3, result.Data);
            Assert.Equal("Hierarchy validation succeeded", result.Message);
        }

        [Fact]
        public async Task ValidateNoCycleAsync_WhenNewParentDoesNotExist_ShouldBreakAndReturnSuccess()
        {
            var scenario = CreateHierarchyValidatorScenario();

            var result = await scenario.Validator.ValidateNoCycleAsync(departmentId: 10, newParentId: 999);

            Assert.True(result.Success);
            Assert.Equal(999, result.Data);
            Assert.Equal("Hierarchy validation succeeded", result.Message);
        }

        #endregion
    }
}
