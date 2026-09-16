using DiplomaGit.Application.Users.Errors;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Domain.Users;
using ErrorOr;

namespace DiplomaGit.Application.Users.Services;

internal static class UserInputValidator
{
    public static List<Error> Validate(ExternalIdentity identity)
    {
        var errors = new List<Error>();

        AddIdentityErrorIfPresent(errors, UserRules.ValidateIdentityIssuer(identity.Issuer));
        AddIdentityErrorIfPresent(errors, UserRules.ValidateIdentitySubject(identity.Subject));
        AddIdentityErrorIfPresent(errors, UserRules.ValidateUsername(identity.Username));
        AddIdentityErrorIfPresent(errors, UserRules.ValidateEmail(identity.Email, identity.EmailVerified));

        return errors;
    }

    public static ErrorOr<Success> ValidateDisplayName(string displayName)
    {
        var violation = UserRules.ValidateDisplayName(displayName);
        return violation is null
            ? Result.Success
            : UserErrors.FromRuleViolation(violation);
    }

    private static void AddIdentityErrorIfPresent(List<Error> errors, UserRuleViolation? violation)
    {
        if (violation is not null)
            errors.Add(UserErrors.InvalidIdentityClaim(violation));
    }
}
