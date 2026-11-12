namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record CommentReplyResponse(Guid Id, Guid AuthorUserId, string AuthorName, string Text, DateTime CreatedAtUtc, bool IsDeleted = false);
public sealed record CommentRepliesResponse(IReadOnlyCollection<CommentReplyResponse> Items, bool HasMore, bool CanReply);
