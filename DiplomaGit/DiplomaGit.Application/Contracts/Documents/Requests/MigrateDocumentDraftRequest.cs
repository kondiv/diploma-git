using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record MigrateDocumentDraftRequest
{
    public required string Title { get; init; }
    public required IReadOnlyList<LegacyDraftBlock> Blocks { get; init; }
}

public sealed record LegacyDraftBlock
{
    public required string Type { get; init; }
    public required string Text { get; init; }
    public DocumentBlock? Source { get; init; }
}
