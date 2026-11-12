namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record CreateCommentReplyRequest(Guid RequestId, string Text);
