using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Errors;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Controllers;
using ErrorOr;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Users;

public sealed class UsersControllerTests
{
    [Theory]
    [InlineData("", false)]
    [InlineData("?v=old", false)]
    [InlineData("?v=old&cache=2", false)]
    [InlineData("?v=old", true)]
    public async Task AvatarResponsesCannotBeCached(string query, bool missing)
    {
        // Arrange
        var userId = Guid.NewGuid();
        var service = new Mock<IUserService>();
        service.Setup(value => value.GetAvatarAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(missing ? (ErrorOr<AvatarFile>)UserErrors.AvatarNotFound(userId)
                : new AvatarFile([1, 2], "image/png", "etag"));
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllers();
        using var provider = services.BuildServiceProvider();
        var controller = new UsersController(service.Object, Mock.Of<IGroupService>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestServices = provider }
            }
        };
        controller.Request.QueryString = new QueryString(query);

        // Act
        var result = await controller.GetAvatar(userId, CancellationToken.None);

        // Assert
        Assert.Equal("no-store", controller.Response.Headers.CacheControl.ToString());
        if (missing)
            Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<ObjectResult>(result).StatusCode);
        else
            Assert.IsType<FileContentResult>(result);
    }

    [Fact]
    public async Task ProfileUrlBypassesPreviouslyImmutableCache()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var service = new Mock<IUserService>();
        service.Setup(value => value.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PublicUserProfile(userId, "username", "Name", "VERSION"));
        var url = new Mock<IUrlHelper>();
        object? routeValues = null;
        url.Setup(value => value.Action(It.IsAny<UrlActionContext>()))
            .Callback<UrlActionContext>(context => routeValues = context.Values)
            .Returns((string?)null);
        var controller = new UsersController(service.Object, Mock.Of<IGroupService>()) { Url = url.Object };

        // Act
        var result = await controller.GetUser(userId, CancellationToken.None);

        // Assert
        var response = Assert.IsType<DiplomaGit.Application.Contracts.Users.Responses.PublicUserResponse>(
            Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.EndsWith("?v=VERSION&cache=2", response.AvatarUrl);
        Assert.NotNull(routeValues);
        Assert.Equal(2, routeValues.GetType().GetProperty("cache")!.GetValue(routeValues));
    }
}
