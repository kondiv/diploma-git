using DiplomaGit.Domain.Common;

namespace DiplomaGit.Infrastructure.Persistence;

/// <summary>Durable invalidation, saved in the business transaction. Resource IDs are never sent to clients.</summary>
public sealed class StateChange : Entity
{
    public Guid? GroupId { get; private set; }
    public Guid? DocumentId { get; private set; }
    public Guid? InvitationId { get; private set; }
    public string Kind { get; private set; } = null!;
    public Guid[] Recipients { get; private set; } = [];
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime DueAtUtc { get; private set; }

    private StateChange()
    {
    }

    private StateChange(Guid id) : base(id)
    {
    }

    public static StateChange Create(
        Guid? groupId,
        string kind,
        IEnumerable<Guid> recipients,
        DateTime now,
        DateTime? dueAt = null,
        Guid? invitationId = null,
        Guid? documentId = null) => new(Guid.CreateVersion7())
    {
        GroupId = groupId,
        DocumentId = documentId,
        Kind = kind,
        Recipients = recipients.Distinct().ToArray(),
        CreatedAtUtc = now,
        DueAtUtc = dueAt ?? now,
        InvitationId = invitationId
    };
}
