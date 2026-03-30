using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using NexTrack.Controllers;
using NexTrack.Data;
using NexTrack.Models;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace NexTrack.Tests
{
    public class ItemsControllerTests
    {
        private ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: System.Guid.NewGuid().ToString())
                .Options;
            return new ApplicationDbContext(options);
        }

        private ItemsController CreateController(ApplicationDbContext context, bool isAuthenticated = true)
        {
            var controller = new ItemsController(context);
            var sessionMock = new Mock<ISession>();

            if (isAuthenticated)
            {
                byte[] value = Encoding.UTF8.GetBytes("test@example.com");
                sessionMock.Setup(s => s.TryGetValue("UserEmail", out value)).Returns(true);
            }
            else
            {
                byte[] value = null;
                sessionMock.Setup(s => s.TryGetValue("UserEmail", out value)).Returns(false);
            }

            var httpContextMock = new Mock<HttpContext>();
            httpContextMock.Setup(c => c.Session).Returns(sessionMock.Object);

            var tempData = new TempDataDictionary(httpContextMock.Object, Mock.Of<ITempDataProvider>());

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = httpContextMock.Object
            };
            controller.TempData = tempData;

            return controller;
        }

        [Fact]
        public async Task Index_Get_ReturnsViewWithRootItems_WhenAuthenticated()
        {
            // Arrange
            using var context = CreateDbContext();
            context.Items.Add(new Item { Id = 1, Name = "Root 1", Weight = 10, Status = "pending" });
            context.Items.Add(new Item { Id = 2, Name = "Child 1", Weight = 5, ParentId = 1, Status = "pending" });
            await context.SaveChangesAsync();

            var controller = CreateController(context);

            // Act
            var result = await controller.Index(null, null) as ViewResult;
            var model = result?.Model as List<Item>;

            // Assert
            Assert.NotNull(result);
            Assert.NotNull(model);
            Assert.Single(model); // Only root item
            Assert.Equal("Root 1", model[0].Name);
        }

        [Fact]
        public async Task Create_Post_RedirectsToIndex_WithValidData()
        {
            // Arrange
            using var context = CreateDbContext();
            var controller = CreateController(context);

            // Act
            var result = await controller.Create("Test Item", 100m) as RedirectToActionResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Index", result.ActionName);
            Assert.Equal(1, await context.Items.CountAsync());
            Assert.Equal("Item created successfully!", controller.TempData["Success"]);
        }

        [Fact]
        public async Task Create_Post_RedirectsToIndexWithError_IfWeightIsZero()
        {
            // Arrange
            using var context = CreateDbContext();
            var controller = CreateController(context);

            // Act
            var result = await controller.Create("Test Item", 0m) as RedirectToActionResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Index", result.ActionName);
            Assert.Empty(await context.Items.ToListAsync());
            Assert.Equal("Weight must be greater than 0.", controller.TempData["Error"]);
        }

        [Fact]
        public async Task Create_Post_RedirectsToIndexWithError_IfNameMissing()
        {
            // Arrange
            using var context = CreateDbContext();
            var controller = CreateController(context);

            // Act
            var result = await controller.Create("", 100m) as RedirectToActionResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Index", result.ActionName);
            Assert.Empty(await context.Items.ToListAsync());
            Assert.Equal("Item name is required.", controller.TempData["Error"]);
        }

        [Fact]
        public async Task Create_Post_RedirectsToAccountLogin_IfNotAuthenticated()
        {
            // Arrange
            using var context = CreateDbContext();
            var controller = CreateController(context, isAuthenticated: false);

            // Act
            var result = await controller.Create("Test", 100m) as RedirectToActionResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Login", result.ActionName);
            Assert.Equal("Account", result.ControllerName);
        }
        
        [Fact]
        public async Task Process_Post_ReturnsViewWithModelError_IfNoChildren()
        {
            // Arrange
            using var context = CreateDbContext();
            var parent = new Item { Id = 1, Name = "Root", Weight = 10, Status = "pending" };
            context.Items.Add(parent);
            await context.SaveChangesAsync();

            var controller = CreateController(context);
            var model = new ProcessItemViewModel
            {
                ParentId = 1,
                Children = new List<ChildItemInput>() // Empty children list
            };

            // Act
            var result = await controller.Process(model) as ViewResult;

            // Assert
            Assert.NotNull(result);
            Assert.False(controller.ModelState.IsValid);
            Assert.True(controller.ModelState.ContainsKey(""));
        }

        [Fact]
        public async Task Process_Post_Success_UpdatesParentStatus_AndAddsChildren()
        {
            // Arrange
            using var context = CreateDbContext();
            var parent = new Item { Id = 1, Name = "Root", Weight = 100, Status = "pending" };
            context.Items.Add(parent);
            await context.SaveChangesAsync();

            var controller = CreateController(context);
            var model = new ProcessItemViewModel
            {
                ParentId = 1,
                Children = new List<ChildItemInput>
                {
                    new ChildItemInput { Name = "Child A", Weight = 40 },
                    new ChildItemInput { Name = "Child B", Weight = 60 }
                }
            };

            // Act
            var result = await controller.Process(model) as RedirectToActionResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Process", result.ActionName);
            
            var dbParent = await context.Items.FindAsync(1);
            Assert.Equal("processed", dbParent.Status);

            var children = await context.Items.Where(i => i.ParentId == 1).ToListAsync();
            Assert.Equal(2, children.Count);
            Assert.Equal("pending", children[0].Status);
        }
        
        [Fact]
        public async Task DeleteItemAndChildren_CascadesSuccessfully()
        {
            // Arrange
            using var context = CreateDbContext();
            context.Items.Add(new Item { Id = 1, Name = "Parent", Weight = 100, Status = "processed" });
            context.Items.Add(new Item { Id = 2, Name = "Child 1", Weight = 50, ParentId = 1, Status = "pending" });
            context.Items.Add(new Item { Id = 3, Name = "Child 2", Weight = 50, ParentId = 1, Status = "pending" });
            await context.SaveChangesAsync();

            var controller = CreateController(context);

            // Act
            var result = await controller.Delete(1) as RedirectToActionResult;

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Index", result.ActionName);
            Assert.Empty(await context.Items.ToListAsync());
        }
    }
}
