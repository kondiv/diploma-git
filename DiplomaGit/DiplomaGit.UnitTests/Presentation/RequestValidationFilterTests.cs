using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Application.Groups.Validation;
using DiplomaGit.Filters;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DiplomaGit.UnitTests.Presentation;

public sealed class RequestValidationFilterTests
{
    [Fact]
    public async Task InvalidRequestReturnsValidationProblemWithoutCallingAction()
    {
        // Arrange
        var services = new ServiceCollection()
            .AddSingleton<IValidator<CreateGroupRequest>, CreateGroupRequestValidator>()
            .BuildServiceProvider();
        var filter = new RequestValidationFilter(services);
        var context = CreateContext(new CreateGroupRequest { Name = " " });
        var actionCalled = false;

        // Act
        await filter.OnActionExecutionAsync(context, () =>
        {
            actionCalled = true;
            return Task.FromResult(new ActionExecutedContext(
                context,
                [],
                controller: null!));
        });

        // Assert
        var badRequest = Assert.IsType<BadRequestObjectResult>(context.Result);
        var problem = Assert.IsType<ValidationProblemDetails>(badRequest.Value);
        Assert.False(actionCalled);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
        Assert.Contains(nameof(CreateGroupRequest.Name), problem.Errors.Keys);
    }

    [Fact]
    public async Task ValidRequestContinuesToAction()
    {
        // Arrange
        var services = new ServiceCollection()
            .AddSingleton<IValidator<CreateGroupRequest>, CreateGroupRequestValidator>()
            .BuildServiceProvider();
        var filter = new RequestValidationFilter(services);
        var context = CreateContext(new CreateGroupRequest { Name = "Group" });
        var actionCalled = false;

        // Act
        await filter.OnActionExecutionAsync(context, () =>
        {
            actionCalled = true;
            return Task.FromResult(new ActionExecutedContext(
                context,
                [],
                controller: null!));
        });

        // Assert
        Assert.True(actionCalled);
        Assert.Null(context.Result);
    }

    private static ActionExecutingContext CreateContext(CreateGroupRequest request)
    {
        var httpContext = new DefaultHttpContext();
        var actionContext = new ActionContext(
            httpContext,
            new RouteData(),
            new ActionDescriptor(),
            new ModelStateDictionary());

        return new ActionExecutingContext(
            actionContext,
            [],
            new Dictionary<string, object?> { ["request"] = request },
            controller: null!);
    }
}
