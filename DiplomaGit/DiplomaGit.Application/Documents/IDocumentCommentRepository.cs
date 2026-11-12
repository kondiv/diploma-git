using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Documents;

public interface IDocumentCommentRepository
{
    Task<IReadOnlyCollection<CommentReplyResponse>> ListRepliesAsync(Guid documentId, Guid commentId, int page, int pageSize, CancellationToken cancellationToken);
    Task<DocumentCommentReply?> FindReplyAsync(Guid documentId, Guid commentId, Guid authorId, Guid requestId, CancellationToken cancellationToken);
    void AddReply(DocumentCommentReply reply);
    Task<DocumentComment?> GetAsync(
        Guid documentId,
        Guid commentId,
        bool trackChanges,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<DocumentComment>> ListTrackedAsync(
        Guid documentId,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<DocumentCommentResponse>> ListResponsesAsync(
        Guid documentId,
        CancellationToken cancellationToken);

    Task<string?> GetAuthorNameAsync(
        Guid authorUserId,
        CancellationToken cancellationToken);

    void Add(DocumentComment comment);
}
