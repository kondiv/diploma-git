using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record UpdateDocumentRequest
{
    public required string Title { get; init; }
    public Guid? StyleId { get; init; }
    public required DocumentContent Content { get; init; }
}
