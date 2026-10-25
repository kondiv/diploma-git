using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Documents;

public sealed class DocumentTemplate : Entity
{
    public string Name { get; private set; } = null!;
    public Guid? CreatedByUserId { get; private set; }
    public Guid? GroupId { get; private set; }
    public bool IsSystem => CreatedByUserId is null && GroupId is null;
    public Guid StyleId { get; private set; }
    public string StructureJson { get; private set; } = null!;
    public DocumentStructureDefinition Structure =>
        DocumentDefinitionJson.DeserializeStructure(StructureJson);
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private DocumentTemplate() { }

    private DocumentTemplate(string name, Guid? createdByUserId, Guid? groupId, DocumentStyle style,
        string structureJson) : base(Guid.CreateVersion7())
    {
        Name = DocumentRules.Name(name, DocumentConstraints.DefinitionNameMaxLength, nameof(name));
        CreatedByUserId = createdByUserId;
        GroupId = groupId;
        EnsureStyleScope(style);
        StyleId = style.Id;
        StructureJson = DocumentRules.JsonObject(structureJson, nameof(structureJson));
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = CreatedAtUtc;
    }

    public static DocumentTemplate CreateSystem(string name, DocumentStyle style, string structureJson) =>
        new(name, null, null, style, structureJson);

    public static DocumentTemplate CreateSystem(
        string name,
        DocumentStyle style,
        DocumentStructureDefinition structure) =>
        new(name, null, null, style, DocumentDefinitionJson.Serialize(structure));

    public static DocumentTemplate CreatePersonal(string name, Guid userId, DocumentStyle style,
        string structureJson)
    {
        DocumentRules.RequireId(userId, nameof(userId));
        return new DocumentTemplate(name, userId, null, style, structureJson);
    }

    public static DocumentTemplate CreatePersonal(string name, Guid userId, DocumentStyle style, DocumentStructureDefinition structure) =>
        CreatePersonal(name, userId, style, DocumentDefinitionJson.Serialize(structure));

    public static DocumentTemplate CreateForGroup(string name, Guid groupId, Guid createdByUserId, DocumentStyle style, DocumentStructureDefinition structure) =>
        CreateForGroup(name, groupId, createdByUserId, style, DocumentDefinitionJson.Serialize(structure));

    public static DocumentTemplate CreateForGroup(string name, Guid groupId, Guid createdByUserId,
        DocumentStyle style, string structureJson)
    {
        DocumentRules.RequireId(groupId, nameof(groupId));
        DocumentRules.RequireId(createdByUserId, nameof(createdByUserId));
        return new DocumentTemplate(name, createdByUserId, groupId, style, structureJson);
    }

    public void Rename(string name)
    {
        EnsureEditable();
        Name = DocumentRules.Name(name, DocumentConstraints.DefinitionNameMaxLength, nameof(name));
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void ReplaceStructureJson(string structureJson)
    {
        EnsureEditable();
        StructureJson = DocumentRules.JsonObject(structureJson, nameof(structureJson));
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void ReplaceStructure(DocumentStructureDefinition structure)
    {
        EnsureEditable();
        StructureJson = DocumentDefinitionJson.Serialize(structure);
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void ChangeStyle(DocumentStyle style)
    {
        EnsureEditable();
        EnsureStyleScope(style);
        if (StyleId == style.Id)
            return;
        StyleId = style.Id;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    private void EnsureStyleScope(DocumentStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        var allowed = IsSystem
            ? style.IsSystem
            : GroupId.HasValue
                ? style.IsSystem || style.GroupId == GroupId.Value
                : style.IsSystem || style.GroupId is null && style.CreatedByUserId == CreatedByUserId;
        if (!allowed)
            throw new ArgumentException("Стиль должен принадлежать той же области, что и шаблон.", nameof(style));
    }

    private void EnsureEditable()
    {
        if (IsSystem)
            throw new InvalidOperationException("Системный шаблон нельзя изменять.");
    }
}
