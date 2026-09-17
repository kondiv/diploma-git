using DiplomaGit.Application.Users.Models;
using DiplomaGit.Domain.Users;
using FluentValidation;
using FluentValidation.Results;

namespace DiplomaGit.Application.Users.Validation;

public sealed class ExternalIdentityValidator : AbstractValidator<ExternalIdentity>
{
    public ExternalIdentityValidator()
    {
        RuleFor(identity => identity.Issuer)
            .Custom((value, context) => AddFailure(
                context,
                UserRules.ValidateIdentityIssuer(value)));

        RuleFor(identity => identity.Subject)
            .Custom((value, context) => AddFailure(
                context,
                UserRules.ValidateIdentitySubject(value)));

        RuleFor(identity => identity.Username)
            .Custom((value, context) => AddFailure(
                context,
                UserRules.ValidateUsername(value)));

        RuleFor(identity => identity)
            .Custom((identity, context) => AddFailure(
                context,
                UserRules.ValidateEmail(identity.Email, identity.EmailVerified)));
    }

    private static void AddFailure(
        ValidationContext<ExternalIdentity> context,
        UserRuleViolation? violation)
    {
        if (violation is null)
            return;

        context.AddFailure(new ValidationFailure(violation.Field, violation.Description)
        {
            ErrorCode = violation.Code,
            CustomState = violation
        });
    }
}
