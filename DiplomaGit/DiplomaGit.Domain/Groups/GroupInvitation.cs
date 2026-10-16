using DiplomaGit.Domain.Common;
using DiplomaGit.Domain.Users;
using System.Net.Mail;

namespace DiplomaGit.Domain.Groups;

public sealed class GroupInvitation : Entity
{
    public const int DefaultLifetimeDays = 3;
    public const int MaxLifetimeDays = 30;

    public Guid GroupId { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public Guid? RecipientUserId { get; private set; }

    public string Email { get; private set; } = null!;
    public string NormalizedEmail { get; private set; } = null!;

    public InvitationStatus Status { get; private set; }
    public int? Lifetime { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }

    private GroupInvitation()
    {
    }
    private GroupInvitation(Guid id) : base(id)
    {
    }

    public static bool IsValidEmail(string? email)
    {
        return !string.IsNullOrWhiteSpace(email)
            && email.Trim().Length <= UserConstraints.EmailMaxLength
            && MailAddress.TryCreate(email.Trim(), out var address)
            && address.Address == email.Trim();
    }

    public static string NormalizeEmail(string email)
    {
        if (!IsValidEmail(email))
            throw new ArgumentException("Некорректный email.", nameof(email));

        return UserRules.NormalizeEmail(email, false).NormalizedEmail!;
    }

    public static GroupInvitation Create(Guid groupId, Guid senderId, string email, int? lifetime, DateTime now)
    {
        if (groupId == Guid.Empty || senderId == Guid.Empty)
            throw new ArgumentException("Идентификатор не может быть пустым.");

        var normalizedEmail = NormalizeEmail(email);
        var invitation = new GroupInvitation(Guid.CreateVersion7())
        {
            GroupId = groupId,
            CreatedByUserId = senderId,
            Email = email.Trim(),
            NormalizedEmail = normalizedEmail,
            CreatedAtUtc = now,
            Status = InvitationStatus.Pending
        };
        invitation.Resend(lifetime, now);
        return invitation;
    }

    public bool IsActive(DateTime now) => Status == InvitationStatus.Pending && (ExpiresAtUtc is null || ExpiresAtUtc > now);
    public InvitationStatus EffectiveStatus(DateTime now) => Status == InvitationStatus.Pending && !IsActive(now) ? InvitationStatus.Expired : Status;

    public static bool IsValidLifetime(int? lifetime) => !lifetime.HasValue || (lifetime.Value >= 1 && lifetime.Value <= MaxLifetimeDays);

    public void Resend(int? lifetime, DateTime now)
    {
        if (Status != InvitationStatus.Pending && Status != InvitationStatus.Expired)
            throw new InvalidOperationException("Завершённое приглашение нельзя отправить повторно.");
        if (!IsValidLifetime(lifetime))
            throw new ArgumentOutOfRangeException(nameof(lifetime), "Срок должен составлять от 1 до 30 дней либо быть null для бессрочного приглашения.");

        ExpiresAtUtc = lifetime.HasValue ? now.AddDays(lifetime.Value) : null;
        Lifetime = lifetime;
        Status = InvitationStatus.Pending;
        UpdatedAtUtc = now;
    }

    public void Bind(Guid userId, string verifiedEmail)
    {
        if (userId == Guid.Empty || NormalizedEmail != NormalizeEmail(verifiedEmail)
            || (RecipientUserId is not null && RecipientUserId != userId))
            throw new InvalidOperationException("Приглашение недоступно этому получателю.");
        RecipientUserId = userId;
    }

    public void Accept(Guid userId, string verifiedEmail, DateTime now) => Respond(userId, verifiedEmail, InvitationStatus.Accepted, now);
    public void Reject(Guid userId, string verifiedEmail, DateTime now) => Respond(userId, verifiedEmail, InvitationStatus.Rejected, now);

    private void Respond(Guid userId, string verifiedEmail, InvitationStatus status, DateTime now)
    {
        if (!IsActive(now))
            throw new InvalidOperationException("Приглашение завершено или истекло.");

        Bind(userId, verifiedEmail);
        Status = status;
        UpdatedAtUtc = now;
    }

    public void Cancel(DateTime now)
    {
        if (!IsActive(now))
            throw new InvalidOperationException("Приглашение завершено или истекло.");
        Status = InvitationStatus.Cancelled;
        UpdatedAtUtc = now;
    }

    public void Expire(DateTime now)
    {
        if (Status != InvitationStatus.Pending || IsActive(now))
            throw new InvalidOperationException("Срок приглашения ещё не истёк.");
        Status = InvitationStatus.Expired;
        UpdatedAtUtc = now;
    }
}
