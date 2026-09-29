namespace DiplomaGit.Domain.Documents;

public sealed class DocumentUserAccess
{
    public Guid UserId { get; private set; }
    public Guid DocumentId { get; private set; }
    public bool CanView { get; private set; }
    public bool CanComment { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanManageGit { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private DocumentUserAccess() { }

    private DocumentUserAccess(
        Guid userId,
        Guid documentId,
        DocumentAccessLevel accessLevel)
    {
        DocumentRules.RequireId(userId, nameof(userId));
        DocumentRules.RequireId(documentId, nameof(documentId));

        UserId = userId;
        DocumentId = documentId;
        CreatedAtUtc = DateTime.UtcNow;
        UpdatedAtUtc = CreatedAtUtc;
        Grant(accessLevel);
    }

    public static DocumentUserAccess Create(
        Guid userId,
        Guid documentId,
        DocumentAccessLevel accessLevel) =>
        new(userId, documentId, accessLevel);

    public void Grant(DocumentAccessLevel accessLevel)
    {
        if (!Enum.IsDefined(accessLevel))
            throw new ArgumentOutOfRangeException(nameof(accessLevel));

        CanView = true;

        switch (accessLevel)
        {
            case DocumentAccessLevel.View:
                break;
            case DocumentAccessLevel.Comment:
                CanComment = true;
                break;
            case DocumentAccessLevel.Edit:
                CanComment = true;
                CanEdit = true;
                break;
            case DocumentAccessLevel.ManageGit:
                CanComment = true;
                CanEdit = true;
                CanManageGit = true;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(accessLevel));
        }

        UpdatedAtUtc = DateTime.UtcNow;
    }
}
