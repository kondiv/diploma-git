using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Documents;

public sealed class Document : Entity
{
    public string Title { get; private set; } = null!;
    public Guid CreatedByUserId { get; private set; }
    public Guid? GroupId { get; private set; }
    public Guid? TemplateId { get; private set; }
    public Guid? StyleId { get; private set; }
    public string? StorageKey { get; private set; }
    public string ContentJson { get; private set; } = "{}";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private Document() { }

    private Document(
        string title,
        Guid createdByUserId,
        Guid? groupId,
        Guid? templateId,
        Guid? styleId,
        string? storageKey,
        string contentJson) : base(Guid.CreateVersion7())
    {
        Title = DocumentRules.Name(title, DocumentConstraints.TitleMaxLength, nameof(title));
        DocumentRules.RequireId(createdByUserId, nameof(createdByUserId));
        if (styleId == Guid.Empty)
            throw new ArgumentException("Идентификатор стиля не может быть пустым.", nameof(styleId));

        CreatedByUserId = createdByUserId;
        GroupId = groupId;
        TemplateId = templateId;
        StyleId = styleId;
        StorageKey = storageKey is null ? null : DocumentRules.StorageKey(storageKey);
        ContentJson = DocumentRules.JsonObject(contentJson, nameof(contentJson));
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = CreatedAtUtc;
    }

    public static Document CreateDraft(
        string title,
        Guid userId,
        Guid? styleId,
        string contentJson = "{}") =>
        new(title, userId, null, null, styleId, null, contentJson);

    public static Document CreateGroupDraft(
        string title,
        Guid groupId,
        Guid userId,
        Guid? styleId,
        string contentJson = "{}")
    {
        DocumentRules.RequireId(groupId, nameof(groupId));
        return new Document(title, userId, groupId, null, styleId, null, contentJson);
    }

    public static Document CreatePersonal(
        string title,
        Guid userId,
        DocumentTemplate template,
        string storageKey)
    {
        ArgumentNullException.ThrowIfNull(template);
        var document = new Document(
            title,
            userId,
            null,
            template.Id,
            template.StyleId,
            storageKey,
            "{}");
        document.EnsureTemplateScope(template);
        return document;
    }

    public static Document CreateForGroup(
        string title,
        Guid groupId,
        Guid createdByUserId,
        DocumentTemplate template,
        string storageKey)
    {
        DocumentRules.RequireId(groupId, nameof(groupId));
        ArgumentNullException.ThrowIfNull(template);
        var document = new Document(
            title,
            createdByUserId,
            groupId,
            template.Id,
            template.StyleId,
            storageKey,
            "{}");
        document.EnsureTemplateScope(template);
        return document;
    }

    public void Update(string title, Guid? styleId, string storageKey)
    {
        if (styleId == Guid.Empty)
            throw new ArgumentException("Идентификатор стиля не может быть пустым.", nameof(styleId));

        Title = DocumentRules.Name(title, DocumentConstraints.TitleMaxLength, nameof(title));
        StyleId = styleId;
        StorageKey = DocumentRules.StorageKey(storageKey);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void AttachContent(string storageKey)
    {
        if (StorageKey is not null)
            throw new InvalidOperationException("Файл содержимого уже назначен документу.");

        StorageKey = DocumentRules.StorageKey(storageKey);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void InitializeTemplate(DocumentTemplate template)
    {
        if (StorageKey is not null || TemplateId is not null)
            throw new InvalidOperationException("Шаблон выбирается при создании документа.");
        EnsureTemplateScope(template);
        TemplateId = template.Id;
        StyleId ??= template.StyleId;
    }

    public void Rename(string title)
    {
        Title = DocumentRules.Name(title, DocumentConstraints.TitleMaxLength, nameof(title));
        UpdatedAtUtc = DateTime.UtcNow;
    }

    private void EnsureTemplateScope(DocumentTemplate template)
    {
        var allowed = GroupId.HasValue
            ? template.GroupId == GroupId.Value
            : template.IsSystem || template.GroupId is null && template.CreatedByUserId == CreatedByUserId;
        if (!allowed)
            throw new ArgumentException("Шаблон должен принадлежать документу или его группе.", nameof(template));
    }
}
