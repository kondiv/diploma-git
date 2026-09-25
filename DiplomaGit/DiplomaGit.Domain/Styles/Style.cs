using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Styles;

public sealed class Style : Entity
{
    public string Name { get; private set; } = null!;

    public StyleConfig Config { get; private set; } = StyleConfig.Empty;
    
    public Guid OwnerUserId { get; private set; }
    
    public Guid? GroupId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    private Style()
    {
    }

    private Style(Guid id, string name, StyleConfig config, Guid ownerUserId, Guid? groupId, DateTime createdAtUtc)
        : base(id)
    {
        Name = name;
        Config = config;
        OwnerUserId = ownerUserId;
        GroupId = groupId;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public static Style Create(string name, StyleConfig config, Guid ownerUserId, Guid? groupId = null)
    {
        if (ownerUserId == Guid.Empty)
            throw new ArgumentException("Идентификатор владельца стиля не может быть пустым.", nameof(ownerUserId));

        if (groupId == Guid.Empty)
            throw new ArgumentException("Идентификатор группы не может быть пустым.", nameof(groupId));

        var normalizedName = NormalizeAndValidateName(name);
        var now = DateTime.UtcNow;

        return new Style(Guid.CreateVersion7(), normalizedName, config, ownerUserId, groupId, now);
    }

    public void Rename(string newName)
    {
        Name = NormalizeAndValidateName(newName);
        Touch();
    }

    public void UpdateConfig(StyleConfig newConfig)
    {
        Config = newConfig ?? throw new ArgumentNullException(nameof(newConfig));
        Touch();
    }

    public void AssignToGroup(Guid groupId)
    {
        if (groupId == Guid.Empty)
            throw new ArgumentException("Идентификатор группы не может быть пустым.", nameof(groupId));

        GroupId = groupId;
        Touch();
    }

    public void DetachFromGroup()
    {
        GroupId = null;
        Touch();
    }

    private void Touch() => UpdatedAtUtc = DateTime.UtcNow;

    private static string NormalizeAndValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Название стиля не может быть пустым.", nameof(name));

        var trimmed = name.Trim();
        

        return trimmed;
    }
}