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
        UserRules.EnsureValid(UserRules.ValidateIdentityIssuer(identityIssuer));
        UserRules.EnsureValid(UserRules.ValidateIdentitySubject(identitySubject));

        var normalizedUsername = UserRules.NormalizeUsername(username);
        var normalizedDisplayName = UserRules.NormalizeDisplayName(displayName);
        var (normalizedEmailValue, normalizedEmail) = UserRules.NormalizeEmail(email, emailVerified);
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

    public bool SynchronizeIdentity(string username, string? email, bool emailVerified)
    {
        var normalizedUsername = UserRules.NormalizeUsername(username);
        var (normalizedEmailValue, normalizedEmail) = UserRules.NormalizeEmail(email, emailVerified);

        if (Username == normalizedUsername
            && Email == normalizedEmailValue
            && NormalizedEmail == normalizedEmail
            && EmailVerified == emailVerified)
        {
            return false;
        }

        Username = normalizedUsername;
        Email = normalizedEmailValue;
        NormalizedEmail = normalizedEmail;
        EmailVerified = emailVerified;
        Touch();
        return true;
    }

    public bool ChangeDisplayName(string displayName)
    {
        var normalizedDisplayName = UserRules.NormalizeDisplayName(displayName);

        if (DisplayName == normalizedDisplayName)
            return false;

        DisplayName = normalizedDisplayName;
        Touch();
        return true;
    }

    public bool SetAvatar(string avatarKey)
    {
        var normalizedAvatarKey = UserRules.NormalizeAvatarKey(avatarKey);

        if (AvatarKey == normalizedAvatarKey)
            return false;

        AvatarKey = normalizedAvatarKey;
        Touch();
        return true;
    }

    public bool RemoveAvatar()
    {
        if (AvatarKey is null)
            return false;

        AvatarKey = null;
        Touch();
        return true;
    }

    private void Touch()
    {
        UpdatedAtUtc = DateTime.UtcNow;
    }
}
