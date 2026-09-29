using System.Text.Json;

namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentDetailsResponse
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public Guid? StyleId { get; init; }
    public required JsonElement Content { get; init; }
}
