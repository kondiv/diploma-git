using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Documents;

public sealed class DocumentStyle : Entity
{
    public string Name { get; private set; } = null!;
    public Guid? CreatedByUserId { get; private set; }
    public Guid? GroupId { get; private set; }
    public bool IsSystem => CreatedByUserId is null && GroupId is null;
    public string FormattingJson { get; private set; } = null!;
    public DocumentStyleDefinition Definition => DocumentDefinitionJson.DeserializeStyle(FormattingJson);
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private DocumentStyle() { }

    private DocumentStyle(string name, Guid? createdByUserId, Guid? groupId, string formattingJson)
        : base(Guid.CreateVersion7())
    {
        Name = DocumentRules.Name(name, DocumentConstraints.DefinitionNameMaxLength, nameof(name));
        CreatedByUserId = createdByUserId;
        GroupId = groupId;
        FormattingJson = DocumentRules.JsonObject(formattingJson, nameof(formattingJson));
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = CreatedAtUtc;
    }

    public static DocumentStyle CreateSystem(string name, string formattingJson) =>
        new(name, null, null, formattingJson);

    public static DocumentStyle CreateSystem(string name, DocumentStyleDefinition definition) =>
        new(name, null, null, DocumentDefinitionJson.Serialize(definition));

    public static DocumentStyle CreatePersonal(string name, Guid userId, string formattingJson)
    {
        DocumentRules.RequireId(userId, nameof(userId));
        return new DocumentStyle(name, userId, null, formattingJson);
    }

    public static DocumentStyle CreatePersonal(
        string name,
        Guid userId,
        DocumentStyleDefinition definition)
    {
        DocumentRules.RequireId(userId, nameof(userId));
        return new DocumentStyle(name, userId, null, DocumentDefinitionJson.Serialize(definition));
    }

    public static DocumentStyle CreateForGroup(string name, Guid groupId, Guid createdByUserId,
        string formattingJson)
    {
        DocumentRules.RequireId(groupId, nameof(groupId));
        DocumentRules.RequireId(createdByUserId, nameof(createdByUserId));
        return new DocumentStyle(name, createdByUserId, groupId, formattingJson);
    }

    public static DocumentStyle CreateForGroup(
        string name,
        Guid groupId,
        Guid createdByUserId,
        DocumentStyleDefinition definition)
    {
        DocumentRules.RequireId(groupId, nameof(groupId));
        DocumentRules.RequireId(createdByUserId, nameof(createdByUserId));
        return new DocumentStyle(
            name,
            createdByUserId,
            groupId,
            DocumentDefinitionJson.Serialize(definition));
    }

    public void Rename(string name)
    {
        EnsureEditable();
        Name = DocumentRules.Name(name, DocumentConstraints.DefinitionNameMaxLength, nameof(name));
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void ReplaceFormattingJson(string formattingJson)
    {
        EnsureEditable();
        FormattingJson = DocumentRules.JsonObject(formattingJson, nameof(formattingJson));
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void ReplaceDefinition(DocumentStyleDefinition definition)
    {
        EnsureEditable();
        FormattingJson = DocumentDefinitionJson.Serialize(definition);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    private void EnsureEditable()
    {
        if (IsSystem)
            throw new InvalidOperationException("Системный стиль нельзя изменять.");
    }
}
