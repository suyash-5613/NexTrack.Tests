using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NexTrack.Controllers;
using NexTrack.Models;
using System.Text;
using Xunit;

namespace NexTrack.Tests
{
    public class AccountControllerTests
    {
        private AccountController CreateControllerWithSession(string userEmail = null)
        {
            var controller = new AccountController();
            var sessionMock = new Mock<ISession>();
            
            if (userEmail != null)
            {
                byte[] value = Encoding.UTF8.GetBytes(userEmail);
                sessionMock.Setup(s => s.TryGetValue("UserEmail", out value)).Returns(true);
            }
            else
            {
                byte[] value = null;
                sessionMock.Setup(s => s.TryGetValue("UserEmail", out value)).Returns(false);
            }

            var httpContextMock = new Mock<HttpContext>();
            httpContextMock.Setup(c => c.Session).Returns(sessionMock.Object);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = httpContextMock.Object
            };

            return controller;
        }

        [Fact]
        public void Login_Get_RedirectsToItems_IfAlreadyLoggedIn()
        {
            // Arrange
            var controller = CreateControllerWithSession("test@example.com");

            // Act
            var result = controller.Login() as RedirectToActionResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Index", result.ActionName);
            Assert.Equal("Items", result.ControllerName);
        }

        [Fact]
        public void Login_Get_ReturnsView_IfNotLoggedIn()
        {
            // Arrange
            var controller = CreateControllerWithSession();

            // Act
            var result = controller.Login() as ViewResult;

            // Assert
            Assert.NotNull(result);
        }

        [Fact]
        public void Login_Post_ReturnsView_IfModelStateInvalid()
        {
            // Arrange
            var controller = CreateControllerWithSession();
            controller.ModelState.AddModelError("Email", "Required");

            var model = new LoginViewModel { Email = "", Password = "" };

            // Act
            var result = controller.Login(model) as ViewResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal(model, result.Model);
        }

        [Fact]
        public void Login_Post_RedirectsToItems_WithValidModel()
        {
            // Arrange
            var controller = CreateControllerWithSession();
            var model = new LoginViewModel { Email = "test@example.com", Password = "password123" };

            // Act
            var result = controller.Login(model) as RedirectToActionResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Index", result.ActionName);
            Assert.Equal("Items", result.ControllerName);
        }

        [Fact]
        public void Logout_ClearsSession_AndRedirectsToLogin()
        {
            // Arrange
            var controller = CreateControllerWithSession("test@example.com");

            // Act
            var result = controller.Logout() as RedirectToActionResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Login", result.ActionName);
            // In typical ISession mock, we'd verify Clear() was called.
            Mock.Get(controller.HttpContext.Session).Verify(s => s.Clear(), Times.Once);
        }
    }
}
