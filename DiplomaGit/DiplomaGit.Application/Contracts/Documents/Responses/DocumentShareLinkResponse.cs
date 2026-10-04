using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentShareLinkResponse
{
    public required Guid Id { get; init; }
    public required Guid DocumentId { get; init; }
    public required DocumentAccessLevel Permission { get; init; }
    public required string Link { get; init; }
    public required DateTime ExpiresAtUtc { get; init; }
}
