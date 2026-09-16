using ErrorOr;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

public static class ControllerBaseExtensions
{
    public static IActionResult Problem(this ControllerBase controller, List<Error> errors)
    {
        if (errors.Count == 0)
            return controller.Problem(statusCode: StatusCodes.Status500InternalServerError);

        if (errors.All(error => error.Type == ErrorType.Validation))
        {
            var validationErrors = errors
                .GroupBy(error => error.Code)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(error => error.Description).ToArray());

            return controller.BadRequest(new ValidationProblemDetails(validationErrors)
            {
                Title = "Validation failed",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var firstError = errors[0];
        var statusCode = firstError.Type switch
        {
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError
        };

        return controller.Problem(
            statusCode: statusCode,
            title: firstError.Code,
            detail: firstError.Description);
    }
}
