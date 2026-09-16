using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Users;

public static class UserRules
{
    public static UserRuleViolation? ValidateIdentityIssuer(string? value) =>
        ValidateRequired(
            value,
            nameof(User.IdentityIssuer),
            "User.InvalidIdentityIssuer",
            UserConstraints.IdentityIssuerMaxLength);

    public static UserRuleViolation? ValidateIdentitySubject(string? value) =>
        ValidateRequired(
            value,
            nameof(User.IdentitySubject),
            "User.InvalidIdentitySubject",
            UserConstraints.IdentitySubjectMaxLength);

    public static UserRuleViolation? ValidateUsername(string? value) =>
        ValidateRequired(
            value,
            nameof(User.Username),
            "User.InvalidUsername",
            UserConstraints.UsernameMaxLength,
            measureTrimmedValue: true);

    public static UserRuleViolation? ValidateDisplayName(string? value) =>
        ValidateRequired(
            value,
            nameof(User.DisplayName),
            "User.InvalidDisplayName",
            UserConstraints.DisplayNameMaxLength,
            measureTrimmedValue: true);

    public static UserRuleViolation? ValidateEmail(string? email, bool emailVerified)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return emailVerified
                ? new UserRuleViolation(
                    "User.VerifiedEmailRequired",
                    nameof(User.Email),
                    "Подтверждённый email не может отсутствовать.")
                : null;
        }

        return email.Trim().Length > UserConstraints.EmailMaxLength
            ? new UserRuleViolation(
                "User.EmailTooLong",
                nameof(User.Email),
                $"Email не может превышать {UserConstraints.EmailMaxLength} символов.")
            : null;
    }

    public static UserRuleViolation? ValidateAvatarKey(string? value) =>
        ValidateRequired(
            value,
            nameof(User.AvatarKey),
            "User.InvalidAvatarKey",
            UserConstraints.AvatarKeyMaxLength,
            measureTrimmedValue: true);

    public static string NormalizeUsername(string value)
    {
        EnsureValid(ValidateUsername(value));
        return value.Trim();
    }

    public static string NormalizeDisplayName(string value)
    {
        EnsureValid(ValidateDisplayName(value));
        return value.Trim();
    }

    public static (string? Email, string? NormalizedEmail) NormalizeEmail(
        string? email,
        bool emailVerified)
    {
        EnsureValid(ValidateEmail(email, emailVerified));

        if (string.IsNullOrWhiteSpace(email))
            return (null, null);

        var trimmedEmail = email.Trim();
        return (trimmedEmail, trimmedEmail.ToLowerInvariant());
    }

    public static string NormalizeAvatarKey(string value)
    {
        EnsureValid(ValidateAvatarKey(value));
        return value.Trim();
    }

    public static void EnsureValid(UserRuleViolation? violation)
    {
        if (violation is not null)
        {
            throw new DomainRuleViolationException(
                violation.Code,
                violation.Field,
                violation.Description);
        }
    }

    private static UserRuleViolation? ValidateRequired(
        string? value,
        string field,
        string code,
        int maxLength,
        bool measureTrimmedValue = false)
    {
        if (string.IsNullOrWhiteSpace(value))
            return new UserRuleViolation(code, field, "Значение не может быть пустым.");

        var measuredValue = measureTrimmedValue ? value.Trim() : value;
        return measuredValue.Length > maxLength
            ? new UserRuleViolation(
                code,
                field,
                $"Значение не может превышать {maxLength} символов.")
            : null;
    }
}
