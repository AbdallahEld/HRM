using HR.Application.Features.Account.Commands.RegisterEmployee;
using HR.Domain.Data.Entities.Identity;
using HR.Domain.Events.Employee;
using HR.Domain.UnitOfWork;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Moq;

namespace HR.Tests.Features.Account
{
    public class RegisterEmployeeTests
    {
        [Fact]
        public async Task Handle_WhenEmailAlreadyExists_ShouldReturnFailureResponse()
        {
            var request = new RegisterEmployeeCommand
            {
                Email = "existing@example.com"
            };

            var existingUser = new User { Email = request.Email };

            var mockUserManager = new Mock<UserManager<User>>(
                Mock.Of<IUserStore<User>>(),
                null, null, null, null, null, null, null, null);

            mockUserManager
                .Setup(um => um.FindByEmailAsync(request.Email))
                .ReturnsAsync(existingUser);

            var handler = new RegisterEmployeeCommandHandler(
                mockUserManager.Object,
                Mock.Of<IUnitOfWork>(),
                Mock.Of<IMediator>());

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);

            mockUserManager.Verify(
                um => um.CreateAsync(
                    It.IsAny<User>(),
                    It.IsAny<string>()),
                Times.Never);
        }

        [Fact]
        public async Task Handle_WhenEmailDoesNotExist_ShouldReturnSuccessResponse()
        {
            var request = new RegisterEmployeeCommand
            {
                Email = "newuser@example.com",
                Password = "P@ssw0rd",
            };

            var mockUserManager = new Mock<UserManager<User>>(
                Mock.Of<IUserStore<User>>(),
                null, null, null, null, null, null, null, null);

            mockUserManager
                .Setup(um => um.FindByEmailAsync(request.Email))
                .ReturnsAsync((User)null);

            mockUserManager
                .Setup(um => um.CreateAsync(
                    It.IsAny<User>(),
                    It.IsAny<string>()))
                .ReturnsAsync(IdentityResult.Success);

            mockUserManager.
                Setup(um => um.AddToRoleAsync(
                    It.IsAny<User>(),
                    "Employee"))
                .ReturnsAsync(IdentityResult.Success);

            var handler = new RegisterEmployeeCommandHandler(
                mockUserManager.Object,
                Mock.Of<IUnitOfWork>(),
                Mock.Of<IMediator>());

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);

            mockUserManager.Verify(
                um => um.CreateAsync(
                    It.IsAny<User>(),
                    request.Password),
                Times.Once);

            mockUserManager.Verify(
                um => um.AddToRoleAsync(
                    It.IsAny<User>(),
                    "Employee"),
                Times.Once);
        }

        [Fact]
        public async Task Handle_WhenCreateAsyncFails_ShouldReturnFailureResponse()
        {
            var request = new RegisterEmployeeCommand
            {
                Email = "newuser@example.com",
                Password = "123456"
            };

            var mockUserManager = new Mock<UserManager<User>>(
                Mock.Of<IUserStore<User>>(),
                null, null, null, null, null, null, null, null);

            var IdentityErrors = new List<IdentityError>
            {
                new IdentityError { Description = "Password is too weak." }
            };

            mockUserManager
                .Setup(um => um.FindByEmailAsync(request.Email))
                .ReturnsAsync((User)null);

            mockUserManager
                .Setup(um => um.CreateAsync(
                    It.IsAny<User>(),
                    It.IsAny<string>()))
                .ReturnsAsync(IdentityResult.Failed(IdentityErrors.ToArray()));

            var handler = new RegisterEmployeeCommandHandler(
                mockUserManager.Object,
                Mock.Of<IUnitOfWork>(),
                Mock.Of<IMediator>());

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);

            Assert.Contains("Password is too weak.", result.Errors);

            mockUserManager.Verify(
                um => um.CreateAsync(
                    It.IsAny<User>(),
                    request.Password),
                Times.Once);

            mockUserManager.Verify(
                um => um.AddToRoleAsync(
                    It.IsAny<User>(),
                    "Employee"),
                Times.Never);
        }

        [Fact]
        public async Task Handle_WhenRegistrationSucceeds_ShouldPublishEmployeeRegisteredEvent()
        {
            var request = new RegisterEmployeeCommand
            {
                Email = "newuser@example.com",
                Password = "P@ssw0rd"
            };

            var mockUserManager = new Mock<UserManager<User>>(
                Mock.Of<IUserStore<User>>(),
                null, null, null, null, null, null, null, null);

            mockUserManager
                .Setup(um => um.FindByEmailAsync(request.Email))
                .ReturnsAsync((User)null);

            mockUserManager
                .Setup(um => um.CreateAsync(
                    It.IsAny<User>(),
                    It.IsAny<string>()))
                .ReturnsAsync(IdentityResult.Success);

            mockUserManager
                .Setup(um => um.AddToRoleAsync(
                    It.IsAny<User>(),
                    "Employee"))
                .ReturnsAsync(IdentityResult.Success);

            var mockUnitOfWork = new Mock<IUnitOfWork>();
            var mockMediator = new Mock<IMediator>();

            var handler = new RegisterEmployeeCommandHandler(
                mockUserManager.Object,
                mockUnitOfWork.Object,
                mockMediator.Object);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.True(result.Success);

            mockMediator.Verify(
                m => m.Publish(
                    It.IsAny<EmployeeRegistered>(),
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task Handle_WhenAddToRoleFails_ShouldReturnFailureResponse()
        {
            var request = new RegisterEmployeeCommand
            {
                Email = "newuser@example.com",
                Password = "StrongPassword123!"
            };

            var roleErrors = new[]
            {
                new IdentityError { Description = "Failed to assign Employee role." }
            };

            var mockUserManager = new Mock<UserManager<User>>(
                Mock.Of<IUserStore<User>>(),
                null, null, null, null, null, null, null, null);

            var mockMediator = new Mock<IMediator>();

            mockUserManager
                .Setup(um => um.FindByEmailAsync(request.Email))
                .ReturnsAsync((User)null);

            mockUserManager
                .Setup(um => um.CreateAsync(
                    It.IsAny<User>(),
                    It.IsAny<string>()))
                .ReturnsAsync(IdentityResult.Success);

            mockUserManager
                .Setup(um => um.AddToRoleAsync(
                    It.IsAny<User>(),
                    "Employee"))
                .ReturnsAsync(IdentityResult.Failed(roleErrors));

            var handler = new RegisterEmployeeCommandHandler(
                mockUserManager.Object,
                Mock.Of<IUnitOfWork>(),
                mockMediator.Object);

            var result = await handler.Handle(request, CancellationToken.None);

            Assert.False(result.Success);

            Assert.Contains(
                "Failed to assign Employee role.",
                result.Errors);

            mockUserManager.Verify(
                um => um.CreateAsync(
                    It.IsAny<User>(),
                    request.Password),
                Times.Once);

            mockUserManager.Verify(
                um => um.AddToRoleAsync(
                    It.IsAny<User>(),
                    "Employee"),
                Times.Once);

            mockUserManager.Verify(
                um => um.DeleteAsync(It.IsAny<User>()),
                Times.Once);

            mockMediator.Verify(
                m => m.Publish(
                    It.IsAny<EmployeeRegistered>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }
}
