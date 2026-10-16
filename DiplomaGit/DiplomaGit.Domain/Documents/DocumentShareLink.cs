using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Documents;

public sealed class DocumentShareLink : Entity
{
    public Guid DocumentId { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DocumentAccessLevel Permission { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public Guid? ClaimedByUserId { get; private set; }
    public DateTime? ClaimedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public bool IsClaimed => ClaimedByUserId is not null;

    private DocumentShareLink()
    {
    }

    private DocumentShareLink(
        Guid documentId,
        Guid createdByUserId,
        string tokenHash,
        DocumentAccessLevel permission,
        DateTime expiresAtUtc) : base(Guid.CreateVersion7())
    {
        DocumentRules.RequireId(documentId, nameof(documentId));
        DocumentRules.RequireId(createdByUserId, nameof(createdByUserId));

        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new ArgumentException("Hash токена приглашения не может быть пустым.", nameof(tokenHash));
        if (!Enum.IsDefined(permission))
            throw new ArgumentOutOfRangeException(nameof(permission));

        var now = DateTime.UtcNow;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(expiresAtUtc, now);

        DocumentId = documentId;
        CreatedByUserId = createdByUserId;
        TokenHash = tokenHash;
        Permission = permission;
        ExpiresAtUtc = expiresAtUtc;
        CreatedAtUtc = now;
    }

    public static DocumentShareLink Create(
        Guid documentId,
        Guid createdByUserId,
        string tokenHash,
        DocumentAccessLevel permission,
        DateTime expiresAtUtc) =>
        new(documentId, createdByUserId, tokenHash, permission, expiresAtUtc);

    public void Claim(Guid userId)
    {
        DocumentRules.RequireId(userId, nameof(userId));

        if (IsClaimed)
            throw new InvalidOperationException("Ссылка уже использована.");
        if (ExpiresAtUtc <= DateTime.UtcNow)
            throw new InvalidOperationException("Срок действия ссылки истёк.");

        ClaimedByUserId = userId;
        ClaimedAtUtc = DateTime.UtcNow;
    }
}
