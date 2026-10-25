using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public interface IDocumentStyleService
{
    Task<ErrorOr<Success>> DeleteAsync(Guid styleId, CancellationToken cancellationToken = default);
    Task<ErrorOr<IReadOnlyCollection<DocumentStyleResponse>>> ListAsync(
        Guid? groupId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentStyleResponse>> CreatePersonalAsync(
        CreateDocumentStyleRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentStyleResponse>> CreateForGroupAsync(
        Guid groupId,
        CreateDocumentStyleRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentStyleResponse>> UpdateAsync(
        Guid styleId,
        UpdateDocumentStyleRequest request,
        CancellationToken cancellationToken = default);
}
