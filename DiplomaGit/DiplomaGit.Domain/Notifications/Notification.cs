using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Notifications;

public sealed class Notification : Entity
{
    public Guid UserId { get; private set; }
    public string Type { get; private set; } = null!;
    public Guid ReferenceId { get; private set; }
    public string Title { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public DateTime? ReadAtUtc { get; private set; }
    public bool PendingDelivery { get; private set; }
    private Notification()
    {
    }
    private Notification(Guid id) : base(id)
    {
    }

    public static Notification Create(Guid userId, string type, Guid referenceId, string title, DateTime now)
    {
        if (userId == Guid.Empty || referenceId == Guid.Empty || string.IsNullOrWhiteSpace(type) || type.Length > 80
            || string.IsNullOrWhiteSpace(title) || title.Length > 300)
            throw new ArgumentException("Некорректное уведомление.");
        return new Notification(Guid.CreateVersion7()) { UserId = userId, Type = type, ReferenceId = referenceId,
            Title = title, CreatedAtUtc = now, UpdatedAtUtc = now, PendingDelivery = true };
    }

    public void Refresh(string title, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 300)
            throw new ArgumentException("Некорректный заголовок.");
        Title = title;
        ReadAtUtc = null;
        UpdatedAtUtc = now;
        PendingDelivery = true;
    }

    public void MarkRead(DateTime now)
    {
        if (ReadAtUtc.HasValue)
            return;
        ReadAtUtc = now;
        UpdatedAtUtc = now;
        PendingDelivery = true;
    }

    public void MarkDelivered() => PendingDelivery = false;
}
