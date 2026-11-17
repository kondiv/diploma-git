namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentEditorResponse
{
    public required DocumentDetailsResponse Document { get; init; }
    public IReadOnlyList<EditorBibliographySource> Sources { get; init; } = [];
    public EditorCitationTarget? CitationTarget { get; init; }
    public IReadOnlyCollection<DocumentCommentResponse> Comments { get; init; } = [];
    public IReadOnlyDictionary<string, EditorImageAsset> Assets { get; init; } = new Dictionary<string, EditorImageAsset>();
    public string? ViewId { get; init; }
    public string? CanvasStyle { get; init; }
    public IReadOnlyList<string>? FragmentOrder { get; init; }
    public IReadOnlyDictionary<string, string>? Fragments { get; init; }
    public required string Html { get; init; }
    public Guid? FocusBlockId { get; init; }
    public string? FocusTablePath { get; init; }
    public int? FocusRow { get; init; }
    public int? FocusColumn { get; init; }
    public int FocusOffset { get; init; }
}

public sealed record EditorBibliographySource(Guid Id, string Text, int Number, string Bookmark);
public sealed record EditorCitationTarget(Guid BlockId, int Offset);

public sealed record EditorImageAsset(string ContentType, string DataBase64);
