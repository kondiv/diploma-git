using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public interface IDocumentCommentService
{
    Task<ErrorOr<CommentRepliesResponse>> ListRepliesAsync(Guid documentId, Guid commentId, GetCommentRepliesRequest request, CancellationToken cancellationToken = default);
    Task<ErrorOr<CommentReplyResponse>> ReplyAsync(Guid documentId, Guid commentId, CreateCommentReplyRequest request, CancellationToken cancellationToken = default);
    Task<ErrorOr<IReadOnlyCollection<DocumentCommentResponse>>> ListAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentCommentResponse>> CreateAsync(
        Guid documentId,
        CreateDocumentCommentRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentCommentResponse>> ResolveAsync(
        Guid documentId,
        Guid commentId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentCommentResponse>> ReopenAsync(
        Guid documentId,
        Guid commentId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<Success>> DeleteAsync(
        Guid documentId,
        Guid commentId,
        CancellationToken cancellationToken = default);
}
