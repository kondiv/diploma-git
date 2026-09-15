using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Groups;

public sealed class GroupMember : Entity
{
    public Guid GroupId { get; private set; }
    public Guid UserId { get; private set; }
    public GroupRole Role { get; private set; }

    private GroupMember()
    {
    }

    private GroupMember(Guid id, Guid groupId, Guid userId, GroupRole role) : base(id)
    {
        GroupId = groupId;
        UserId = userId;
        Role = role;
    }

    internal static GroupMember Create(Guid groupId, Guid userId, GroupRole role)
    {
        if (groupId == Guid.Empty)
            throw new ArgumentException("Идентификатор группы не может быть пустым.", nameof(groupId));

        if (userId == Guid.Empty)
            throw new ArgumentException("Идентификатор пользователя не может быть пустым.", nameof(userId));

        return new GroupMember(Guid.CreateVersion7(), groupId, userId, role);
    }

    internal void ChangeRole(GroupRole newRole)
    {
        if (!Enum.IsDefined(newRole))
            throw new ArgumentOutOfRangeException(nameof(newRole), newRole, "Неизвестная роль участника группы.");

        Role = newRole;
    }
}
