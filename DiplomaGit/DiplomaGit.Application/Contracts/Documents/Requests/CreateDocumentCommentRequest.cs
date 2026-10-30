namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record CreateDocumentCommentRequest
{
    public required string CommitSha { get; init; }
    public required Guid BlockId { get; init; }
    public required int RangeStart { get; init; }
    public required int RangeEnd { get; init; }
    public required string Text { get; init; }
}
