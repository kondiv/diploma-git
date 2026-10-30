using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentDetailsResponse
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string CommitSha { get; init; }
    public Guid? StyleId { get; init; }
    public DocumentStyleResponse? Style { get; init; }
    public required DocumentContent Content { get; init; }
}
