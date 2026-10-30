using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentCommentResponse
{
    public required Guid Id { get; init; }
    public required Guid DocumentId { get; init; }
    public required Guid AuthorUserId { get; init; }
    public required string AuthorName { get; init; }
    public required string CommitSha { get; init; }
    public required Guid BlockId { get; init; }
    public required int RangeStart { get; init; }
    public required int RangeEnd { get; init; }
    public required string SelectedTextHash { get; init; }
    public required string SelectedTextSnapshot { get; init; }
    public required string Text { get; init; }
    public required DocumentCommentStatus Status { get; init; }
    public required bool IsAnchorStale { get; init; }
    public Guid? ResolvedByUserId { get; init; }
    public DateTime? ResolvedAtUtc { get; init; }
    public required bool IsDeleted { get; init; }
    public DateTime? DeletedAtUtc { get; init; }
    public required DateTime CreatedAtUtc { get; init; }
    public required DateTime UpdatedAtUtc { get; init; }
}
