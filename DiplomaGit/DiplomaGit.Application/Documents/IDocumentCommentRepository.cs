using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Documents;

public interface IDocumentCommentRepository
{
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
