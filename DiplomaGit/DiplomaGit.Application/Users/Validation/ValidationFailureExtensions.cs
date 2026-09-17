using DiplomaGit.Domain.Users;
using FluentValidation.Results;

namespace DiplomaGit.Application.Users.Validation;

internal static class ValidationFailureExtensions
{
    public static UserRuleViolation GetUserRuleViolation(this ValidationFailure failure) =>
        failure.CustomState as UserRuleViolation
        ?? throw new InvalidOperationException(
            $"Validation failure '{failure.ErrorCode}' does not contain a user rule violation.");
}
