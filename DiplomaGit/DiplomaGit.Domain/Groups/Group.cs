using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Groups;

public sealed class Group : Entity
{
    private readonly List<GroupMember> _members = [];

    public string Name { get; private set; } = null!;

    public Guid CreatedByUserId { get; private set; }

    public Guid AdminUserId { get; private set; }

    public Guid? PendingAdminUserId { get; private set; }

    public bool MembersCanViewDocuments { get; private set; }

    public GroupLifecycleStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<GroupMember> Members => _members.AsReadOnly();

    public bool EnsureMember(Guid userId) =>
        _members.Any(member => member.UserId == userId);

    public bool CanManage(Guid userId) =>
        userId == AdminUserId
        || _members.Any(member =>
            member.UserId == userId
            && member.Role == GroupRole.Manager);

    public bool EnsureCanManage(Guid userId) =>
        EnsureMember(userId) && CanManage(userId);

    private Group()
    {
    }

    private Group(Guid id, string name, Guid createdByUserId, DateTime createdAtUtc) : base(id)
    {
        Name = name;
        CreatedByUserId = createdByUserId;
        AdminUserId = createdByUserId;
        MembersCanViewDocuments = false;
        Status = GroupLifecycleStatus.Active;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;

        _members.Add(GroupMember.Create(id, createdByUserId, GroupRole.Member));
    }

    public static Group Create(string name, Guid createdByUserId)
    {
        if (createdByUserId == Guid.Empty)
            throw new ArgumentException("Идентификатор создателя группы не может быть пустым.", nameof(createdByUserId));

        var normalizedName = NormalizeAndValidateName(name);
        var now = DateTime.UtcNow;

        return new Group(Guid.CreateVersion7(), normalizedName, createdByUserId, now);
    }

    public void Rename(Guid actingUserId, string newName)
    {
        EnsureActive();
        EnsureCanManageGroup(actingUserId);

        Name = NormalizeAndValidateName(newName);
        Touch();
    }

    public void SetMemberDocumentVisibility(Guid actingUserId, bool membersCanViewDocuments)
    {
        EnsureActive();
        EnsureCanManageGroup(actingUserId);

        if (MembersCanViewDocuments == membersCanViewDocuments)
            return;

        MembersCanViewDocuments = membersCanViewDocuments;
        Touch();
    }

    public GroupMember AddMember(Guid actingUserId, Guid userId)
    {
        EnsureActive();
        EnsureCanManageGroup(actingUserId);

        if (userId == Guid.Empty)
            throw new ArgumentException("Идентификатор пользователя не может быть пустым.", nameof(userId));

        if (_members.Any(m => m.UserId == userId))
            throw new InvalidOperationException($"Пользователь '{userId}' уже состоит в группе '{Id}'.");

        var member = GroupMember.Create(Id, userId, GroupRole.Member);
        _members.Add(member);
        Touch();

        return member;
    }

    public GroupMember AcceptInvitation(GroupInvitation invitation, Guid userId, string verifiedEmail, DateTime now)
    {
        EnsureActive();
        if (invitation.GroupId != Id)
            throw new InvalidOperationException("Приглашение относится к другой группе.");
        if (EnsureMember(userId))
            throw new InvalidOperationException("Пользователь уже состоит в группе.");
        invitation.Accept(userId, verifiedEmail, now);
        var member = GroupMember.Create(Id, userId, GroupRole.Member);
        _members.Add(member);
        Touch();

        return member;
    }

    public void RemoveMember(Guid actingUserId, Guid targetUserId)
    {
        EnsureActive();

        var actingMember = GetMemberOrThrow(actingUserId);
        var targetMember = GetMemberOrThrow(targetUserId);

        if (targetUserId == AdminUserId)
            throw new InvalidOperationException("Текущий администратор не может выйти из группы или быть исключён.");

        var removesSelf = actingUserId == targetUserId;
        if (!removesSelf && actingUserId != AdminUserId && actingMember.Role != GroupRole.Manager)
            throw new InvalidOperationException("Исключать участников может только администратор или руководитель группы.");

        if (removesSelf && targetMember.Role == GroupRole.Manager)
            throw new InvalidOperationException("Руководитель должен передать роль другому участнику перед выходом из группы.");

        if (PendingAdminUserId == targetUserId)
            PendingAdminUserId = null;

        _members.Remove(targetMember);
        Touch();
    }

    public void ChangeMemberRole(Guid actingUserId, Guid targetUserId, GroupRole newRole)
    {
        EnsureActive();

        if (!Enum.IsDefined(newRole))
            throw new ArgumentOutOfRangeException(nameof(newRole), newRole, "Неизвестная роль участника группы.");

        var actingMember = GetMemberOrThrow(actingUserId);
        var targetMember = GetMemberOrThrow(targetUserId);

        if (targetUserId == AdminUserId)
        {
            if (newRole != GroupRole.Member)
                throw new InvalidOperationException("Текущему администратору нельзя назначить групповую роль.");

            return;
        }

        if (actingUserId == AdminUserId)
        {
            ChangeRoleByAdmin(targetMember, newRole);
            return;
        }

        if (actingMember.Role != GroupRole.Manager)
            throw new InvalidOperationException("Изменять роли может только администратор или руководитель группы.");

        if (actingUserId == targetUserId)
        {
            if (newRole != GroupRole.Manager)
                throw new InvalidOperationException("Руководитель не может снять с себя роль без преемника.");

            return;
        }

        if (newRole == GroupRole.Manager)
        {
            actingMember.ChangeRole(GroupRole.Member);
            targetMember.ChangeRole(GroupRole.Manager);
            Touch();
            return;
        }

        if (targetMember.Role == newRole)
            return;

        targetMember.ChangeRole(newRole);
        Touch();
    }

    public void RequestAdminTransfer(Guid actingUserId, Guid targetUserId)
    {
        EnsureActive();
        EnsureCurrentAdmin(actingUserId);

        if (targetUserId == AdminUserId)
            throw new InvalidOperationException("Администрирование уже принадлежит этому пользователю.");

        GetMemberOrThrow(targetUserId);

        if (PendingAdminUserId is not null)
            throw new InvalidOperationException("В группе уже есть ожидающая передача администрирования.");

        PendingAdminUserId = targetUserId;
        Touch();
    }

    public void CancelAdminTransfer(Guid actingUserId)
    {
        EnsureActive();
        EnsureCurrentAdmin(actingUserId);
        EnsurePendingAdminTransfer();

        PendingAdminUserId = null;
        Touch();
    }

    public void RejectAdminTransfer(Guid actingUserId)
    {
        EnsureActive();
        EnsurePendingAdminTransfer();

        if (PendingAdminUserId != actingUserId)
            throw new InvalidOperationException("Отклонить передачу может только её получатель.");

        PendingAdminUserId = null;
        Touch();
    }

    public void AcceptAdminTransfer(Guid actingUserId)
    {
        EnsureActive();
        EnsurePendingAdminTransfer();

        if (PendingAdminUserId != actingUserId)
            throw new InvalidOperationException("Принять передачу может только её получатель.");

        var previousAdmin = GetMemberOrThrow(AdminUserId);
        var nextAdmin = GetMemberOrThrow(actingUserId);

        previousAdmin.ChangeRole(GroupRole.Member);
        nextAdmin.ChangeRole(GroupRole.Member);
        AdminUserId = actingUserId;
        PendingAdminUserId = null;
        Touch();
    }

    public void BeginDeletion(Guid actingUserId, string confirmationName)
    {
        if (Status == GroupLifecycleStatus.Deleting)
            throw new InvalidOperationException("Удаление группы уже выполняется.");

        EnsureCurrentAdmin(actingUserId);

        if (!string.Equals(Name, confirmationName, StringComparison.Ordinal))
            throw new InvalidOperationException("Для удаления нужно указать точное текущее название группы.");

        Status = GroupLifecycleStatus.Deleting;
        Touch();
    }

    public void MarkDeletionFailed()
    {
        if (Status != GroupLifecycleStatus.Deleting)
            throw new InvalidOperationException("Ошибку удаления можно зафиксировать только для удаляемойся группы.");

        Status = GroupLifecycleStatus.DeletionFailed;
        Touch();
    }

    private void ChangeRoleByAdmin(GroupMember targetMember, GroupRole newRole)
    {
        if (targetMember.Role == newRole)
            return;

        if (newRole == GroupRole.Manager)
        {
            var currentManager = _members.FirstOrDefault(m => m.Role == GroupRole.Manager);
            currentManager?.ChangeRole(GroupRole.Member);
        }

        targetMember.ChangeRole(newRole);
        Touch();
    }

    private void EnsureCanManageGroup(Guid actingUserId)
    {
        var actingMember = GetMemberOrThrow(actingUserId);
        if (actingUserId != AdminUserId && actingMember.Role != GroupRole.Manager)
            throw new InvalidOperationException("Управлять группой может только администратор или руководитель.");
    }

    private void EnsureCurrentAdmin(Guid actingUserId)
    {
        GetMemberOrThrow(actingUserId);
        if (actingUserId != AdminUserId)
            throw new InvalidOperationException("Операция доступна только текущему администратору группы.");
    }

    private void EnsurePendingAdminTransfer()
    {
        if (PendingAdminUserId is null)
            throw new InvalidOperationException("В группе нет ожидающей передачи администрирования.");
    }

    private void EnsureActive()
    {
        if (Status != GroupLifecycleStatus.Active)
            throw new InvalidOperationException("Группа недоступна для изменений, пока выполняется её удаление.");
    }

    private GroupMember GetMemberOrThrow(Guid userId) =>
        _members.FirstOrDefault(m => m.UserId == userId)
        ?? throw new InvalidOperationException($"Пользователь '{userId}' не состоит в группе '{Id}'.");

    private void Touch() => UpdatedAtUtc = DateTime.UtcNow;

    private static string NormalizeAndValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Название группы не может быть пустым.", nameof(name));

        var trimmed = name.Trim();

        if (trimmed.Length > GroupConstraints.NameMaxLength)
            throw new ArgumentException(
                $"Название группы не может превышать {GroupConstraints.NameMaxLength} символов.",
                nameof(name));

        return trimmed;
    }
}
