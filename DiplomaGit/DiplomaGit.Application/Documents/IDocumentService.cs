// Задаёт прикладные операции с документами, доступом и импортом.
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using ErrorOr;
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Documents;

public interface IDocumentService
{
    Task<ErrorOr<DocumentHistoryResponse>> ListVersionsAsync(
        Guid documentId, CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentVersionResponse>> CreateVersionAsync(
        Guid documentId, CreateDocumentVersionRequest request, CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentFile>> DownloadVersionAsync(
        Guid documentId, string versionId, CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentContent>> PreviewVersionAsync(
        Guid documentId, string versionId, CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentResponse>> MigrateDraftAsync(MigrateDocumentDraftRequest request, CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentEditorResponse>> GetEditorAsync(Guid documentId, CancellationToken cancellationToken = default);
    Task<ErrorOr<DocumentEditorResponse>> EditAsync(Guid documentId, EditDocumentRequest command, CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentLayout>> CalculateLayoutAsync(
        Guid documentId,
        DocumentContent? draftContent,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentResponse>> ImportPersonalAsync(
        string fileName, byte[] content, Guid? styleId = null, CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentResponse>> ImportPersonalAsync(
        string fileName, byte[] content, Guid? styleId, string? title, string? styleName,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentResponse>> CreateAsync(
        CreateDocumentRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentResponse>> CreateForGroupAsync(
        Guid groupId,
        CreateDocumentRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<IReadOnlyCollection<DocumentListItemResponse>>> ListCreatedAsync(
        CancellationToken cancellationToken = default);

    Task<ErrorOr<IReadOnlyCollection<DocumentListItemResponse>>> ListForGroupAsync(
        Guid groupId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentDetailsResponse>> GetAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentFile>> DownloadAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<UpdateDocumentResponse>> UpdateAsync(
        Guid documentId,
        UpdateDocumentRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentDetailsResponse>> ApplyStyleAsync(
        Guid documentId,
        ApplyDocumentStyleRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<Deleted>> DeleteAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<Deleted>> DeleteForGroupAsync(
        Guid groupId,
        Guid documentId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<IReadOnlyCollection<DocumentUserAccessResponse>>> ListDocumentUsersAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<CreateDocumentShareLinkResult>> CreateShareLinkAsync(
        Guid documentId,
        CreateDocumentShareLinkRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<DocumentShareLinkClaimResponse>> ClaimShareLinkAsync(
        string token,
        CancellationToken cancellationToken = default);
}
