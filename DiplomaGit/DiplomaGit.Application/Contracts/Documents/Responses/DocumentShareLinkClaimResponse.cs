using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentShareLinkClaimResponse
{
    public required Guid DocumentId { get; init; }
    public required DocumentAccessLevel Permission { get; init; }
    public required DateTime ClaimedAtUtc { get; init; }
}
