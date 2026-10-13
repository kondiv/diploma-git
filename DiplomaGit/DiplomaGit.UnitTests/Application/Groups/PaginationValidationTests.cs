using DiplomaGit.Application.Collaboration.Validation;
using DiplomaGit.Application.Contracts.Invitations.Requests;
using DiplomaGit.Application.Contracts.Notifications.Requests;
using DiplomaGit.Controllers;
using DiplomaGit.Filters;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Groups;

public sealed class PaginationValidationTests
{
    [Theory]
    [InlineData(0, 20, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 101, false)]
    [InlineData(int.MaxValue, 100, false)]
    [InlineData(1, 20, true)]
    [InlineData(2, 100, true)]
    public async Task BothListContractsValidateBoundsAndOffsetOverflow(int page, int pageSize, bool expected)
    {
        // Arrange
        var invitations = new GetGroupInvitationsRequest { Page = page, PageSize = pageSize };
        var notifications = new GetNotificationsRequest { Page = page, PageSize = pageSize };
        var invitationsValidator = new GetGroupInvitationsRequestValidator();
        var notificationsValidator = new GetNotificationsRequestValidator();

        // Act
        var invitationsValidation = await invitationsValidator.ValidateAsync(invitations);
        var notificationsValidation = await notificationsValidator.ValidateAsync(notifications);

        // Assert
        Assert.Equal(expected, invitationsValidation.IsValid);
        Assert.Equal(expected, notificationsValidation.IsValid);
    }

    [Fact]
    public async Task RequestFilterRejectsInvalidPaginationBeforeCallingTheAction()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddValidatorsFromAssemblyContaining<GetGroupInvitationsRequestValidator>();
        using var provider = services.BuildServiceProvider();
        var actionContext = new ActionContext(
            new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
        var filters = new List<IFilterMetadata>();
        var context = new ActionExecutingContext(
            actionContext,
            filters,
            new Dictionary<string, object?>
            {
                ["request"] = new GetGroupInvitationsRequest { Page = 0, PageSize = 101 }
            },
            new object());
        var actionCalled = false;

        // Act
        await new RequestValidationFilter(provider).OnActionExecutionAsync(context, () =>
        {
            actionCalled = true;
            return Task.FromResult(new ActionExecutedContext(actionContext, filters, new object()));
        });

        // Assert
        Assert.False(actionCalled);
        var result = Assert.IsType<BadRequestObjectResult>(context.Result);
        var problem = Assert.IsType<ValidationProblemDetails>(result.Value);
        Assert.Contains(nameof(GetGroupInvitationsRequest.Page), problem.Errors.Keys);
        Assert.Contains(nameof(GetGroupInvitationsRequest.PageSize), problem.Errors.Keys);
        Assert.NotNull(typeof(InvitationsController).GetMethod(nameof(InvitationsController.ListGroup))!
            .GetParameters()[1].GetCustomAttributes(typeof(FromQueryAttribute), false).Single());
        Assert.NotNull(typeof(NotificationsController).GetMethod(nameof(NotificationsController.List))!
            .GetParameters()[0].GetCustomAttributes(typeof(FromQueryAttribute), false).Single());
    }
}
