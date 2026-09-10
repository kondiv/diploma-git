using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Groups;

public sealed class Group : Entity
{
    private readonly List<GroupMember> _members = [];

    public string Name { get; private set; } = null!;
    
    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<GroupMember> Members => _members.AsReadOnly();
    
    private Group()
    {
    }

    private Group(Guid id, string name, DateTime createdAtUtc) : base(id)
    {
        Name = name;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public static Group Create(string name)
    {
        var normalizedName = NormalizeAndValidateName(name);
        var now = DateTime.UtcNow;

        return new Group(Guid.CreateVersion7(), normalizedName, now);
    }
    
    public void Rename(string newName)
    {
        Name = NormalizeAndValidateName(newName);
        Touch();
    }
    
    public GroupMember AddMember(Guid userId, GroupRole role = GroupRole.Member)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Идентификатор пользователя не может быть пустым.", nameof(userId));

        if (_members.Any(m => m.UserId == userId))
            throw new InvalidOperationException($"Пользователь '{userId}' уже состоит в группе '{Id}'.");

        var member = GroupMember.Create(Id, userId, role);
        _members.Add(member);
        Touch();

        return member;
    }

    public void RemoveMember(Guid userId)
    {
        var member = GetMemberOrThrow(userId);
        _members.Remove(member);
        Touch();
    }

    public void ChangeMemberRole(Guid actingUserId, Guid targetUserId, GroupRole newRole)
    {
        if (newRole == GroupRole.Reviewer)
        {
            var actingMember = GetMemberOrThrow(actingUserId);
            if (actingMember.Role != GroupRole.Manager)
                throw new InvalidOperationException(
                    "Роль 'Проверяющий' может назначить только руководитель группы.");
        }

        var targetMember = GetMemberOrThrow(targetUserId);
        targetMember.ChangeRole(newRole);
        Touch();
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

        if (trimmed.Length > Constraints.NameMaxLength)
            throw new ArgumentException(
                $"Название группы не может превышать {Constraints.NameMaxLength} символов.",
                nameof(name));

        return trimmed;
    }
}