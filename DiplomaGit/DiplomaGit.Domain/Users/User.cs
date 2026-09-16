using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Users;

public sealed class User : Entity
{
    public string IdentityIssuer { get; private set; } = null!;

    public string IdentitySubject { get; private set; } = null!;

    public string Username { get; private set; } = null!;

    public string DisplayName { get; private set; } = null!;

    public string? Email { get; private set; }

    public string? NormalizedEmail { get; private set; }

    public bool EmailVerified { get; private set; }

    public string? AvatarKey { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    private User()
    {
    }

    private User(
        Guid id,
        string identityIssuer,
        string identitySubject,
        string username,
        string displayName,
        string? email,
        string? normalizedEmail,
        bool emailVerified,
        DateTime createdAtUtc) : base(id)
    {
        IdentityIssuer = identityIssuer;
        IdentitySubject = identitySubject;
        Username = username;
        DisplayName = displayName;
        Email = email;
        NormalizedEmail = normalizedEmail;
        EmailVerified = emailVerified;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public static User Create(
        string identityIssuer,
        string identitySubject,
        string username,
        string displayName,
        string? email,
        bool emailVerified)
    {
        ValidateRequired(identityIssuer, UserConstraints.IdentityIssuerMaxLength, nameof(identityIssuer));
        ValidateRequired(identitySubject, UserConstraints.IdentitySubjectMaxLength, nameof(identitySubject));

        var normalizedUsername = NormalizeRequired(username, UserConstraints.UsernameMaxLength, nameof(username));
        var normalizedDisplayName = NormalizeRequired(
            displayName,
            UserConstraints.DisplayNameMaxLength,
            nameof(displayName));
        var (normalizedEmailValue, normalizedEmail) = NormalizeEmail(email, emailVerified);
        var now = DateTime.UtcNow;

        return new User(
            Guid.CreateVersion7(),
            identityIssuer,
            identitySubject,
            normalizedUsername,
            normalizedDisplayName,
            normalizedEmailValue,
            normalizedEmail,
            emailVerified,
            now);
    }

    public void SynchronizeIdentity(string username, string? email, bool emailVerified)
    {
        var normalizedUsername = NormalizeRequired(username, UserConstraints.UsernameMaxLength, nameof(username));
        var (normalizedEmailValue, normalizedEmail) = NormalizeEmail(email, emailVerified);

        if (Username == normalizedUsername
            && Email == normalizedEmailValue
            && NormalizedEmail == normalizedEmail
            && EmailVerified == emailVerified)
        {
            return;
        }

        Username = normalizedUsername;
        Email = normalizedEmailValue;
        NormalizedEmail = normalizedEmail;
        EmailVerified = emailVerified;
        Touch();
    }

    public void ChangeDisplayName(string displayName)
    {
        var normalizedDisplayName = NormalizeRequired(
            displayName,
            UserConstraints.DisplayNameMaxLength,
            nameof(displayName));

        if (DisplayName == normalizedDisplayName)
            return;

        DisplayName = normalizedDisplayName;
        Touch();
    }

    public void SetAvatar(string avatarKey)
    {
        var normalizedAvatarKey = NormalizeRequired(
            avatarKey,
            UserConstraints.AvatarKeyMaxLength,
            nameof(avatarKey));

        if (AvatarKey == normalizedAvatarKey)
            return;

        AvatarKey = normalizedAvatarKey;
        Touch();
    }

    public void RemoveAvatar()
    {
        if (AvatarKey is null)
            return;

        AvatarKey = null;
        Touch();
    }

    private void Touch() => UpdatedAtUtc = DateTime.UtcNow;

    private static (string? Email, string? NormalizedEmail) NormalizeEmail(
        string? email,
        bool emailVerified)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            if (emailVerified)
                throw new ArgumentException("Отсутствующий email не может быть подтверждён.", nameof(emailVerified));

            return (null, null);
        }

        var normalizedEmailValue = email.Trim();
        if (normalizedEmailValue.Length > UserConstraints.EmailMaxLength)
        {
            throw new ArgumentException(
                $"Email не может превышать {UserConstraints.EmailMaxLength} символов.",
                nameof(email));
        }

        return (normalizedEmailValue, normalizedEmailValue.ToLowerInvariant());
    }

    private static string NormalizeRequired(string value, int maxLength, string parameterName)
    {
        ValidateRequired(value, maxLength, parameterName);
        return value.Trim();
    }

    private static void ValidateRequired(string value, int maxLength, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Значение не может быть пустым.", parameterName);

        if (value.Length > maxLength)
        {
            throw new ArgumentException(
                $"Значение не может превышать {maxLength} символов.",
                parameterName);
        }
    }
}
