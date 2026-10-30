using System.Text.Json.Serialization;

namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record UpdateDocumentResponse
{
    public required string CommitSha { get; init; }

    [JsonPropertyName("updated_at_utc")]
    public required DateTime UpdatedAtUtc { get; init; }
}
