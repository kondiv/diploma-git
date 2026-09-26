using ErrorOr;
using FluentValidation.Results;

namespace DiplomaGit.Application.Groups.Validation;

internal static class ValidationResultExtensions
{
    public static List<Error> ToErrors(this ValidationResult result) =>
        result.Errors
            .Select(failure => Error.Validation(
                failure.ErrorCode,
                failure.ErrorMessage))
            .ToList();
}
