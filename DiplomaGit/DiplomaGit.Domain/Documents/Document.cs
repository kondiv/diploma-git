using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Documents;

public sealed class Document : Entity
{
    public string Title { get; private set; } = null!;
    public Guid CreatedByUserId { get; private set; }
    public Guid? GroupId { get; private set; }
    public Guid TemplateId { get; private set; }
    public string StorageKey { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private Document() { }

    private Document(string title, Guid createdByUserId, Guid? groupId, DocumentTemplate template,
        string storageKey) : base(Guid.CreateVersion7())
    {
        Title = DocumentRules.Name(title, DocumentConstraints.TitleMaxLength, nameof(title));
        DocumentRules.RequireId(createdByUserId, nameof(createdByUserId));
        CreatedByUserId = createdByUserId;
        GroupId = groupId;
        EnsureTemplateScope(template);
        TemplateId = template.Id;
        StorageKey = DocumentRules.StorageKey(storageKey);
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = CreatedAtUtc;
    }

    public static Document CreatePersonal(string title, Guid userId, DocumentTemplate template,
        string storageKey) => new(title, userId, null, template, storageKey);

    public static Document CreateForGroup(string title, Guid groupId, Guid createdByUserId,
        DocumentTemplate template, string storageKey)
    {
        DocumentRules.RequireId(groupId, nameof(groupId));
        return new Document(title, createdByUserId, groupId, template, storageKey);
    }

    public void Rename(string title)
    {
        Title = DocumentRules.Name(title, DocumentConstraints.TitleMaxLength, nameof(title));
        UpdatedAtUtc = DateTime.UtcNow;
    }

    private void EnsureTemplateScope(DocumentTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        var allowed = GroupId is { } groupId
            ? template.GroupId == groupId
            : template.IsSystem || template.GroupId is null && template.CreatedByUserId == CreatedByUserId;
        if (!allowed)
            throw new ArgumentException("Шаблон должен принадлежать документу или его группе.", nameof(template));
    }
}
