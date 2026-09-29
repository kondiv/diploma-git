using System.Text.Json;

namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record UpdateDocumentRequest
{
    public required string Title { get; init; }
    public Guid? StyleId { get; init; }
    public required JsonElement Content { get; init; }
}
