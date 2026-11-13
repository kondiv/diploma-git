namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record GetCommentRepliesRequest
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 30;
}
