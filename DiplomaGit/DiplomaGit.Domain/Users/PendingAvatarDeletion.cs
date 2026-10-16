namespace DiplomaGit.Domain.Users;

public sealed class PendingAvatarDeletion
{
    public Guid Id { get; private set; }
    public string AvatarKey { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }

    private PendingAvatarDeletion() { }

    public static PendingAvatarDeletion Create(string avatarKey) => new()
    {
        Id = Guid.CreateVersion7(),
        AvatarKey = UserRules.NormalizeAvatarKey(avatarKey),
        CreatedAtUtc = DateTime.UtcNow
    };
}
