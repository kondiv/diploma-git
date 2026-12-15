using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using ErrorOr;
using System.Security.Cryptography;
using System.Text;

namespace DiplomaGit.Application.Documents;

public sealed partial class DocumentService(
    ICurrentUserProvider currentUserProvider,
    IDocumentRepository documentRepository,
    IGroupRepository groupRepository,
    IDocumentFileStorage documentFileStorage,
    IDocumentContentCodec documentContentCodec,
    IUnitOfWork unitOfWork,
    IDocumentTemplateRepository templates,
    IDocumentPaginator? paginator = null,
    IDocumentCommentRepository? commentRepository = null,
    TimeProvider? timeProvider = null,
    IDocumentVersionStore? versionStore = null) : IDocumentService
{
    private static readonly TimeSpan ShareLinkLifetime = TimeSpan.FromDays(7);

    public async Task<ErrorOr<IReadOnlyCollection<DocumentListItemResponse>>> ListCreatedAsync(
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var documents = await documentRepository.ListCreatedByUserAsync(
            currentUser.Value.Id,
            cancellationToken);

        return documents.Select(DocumentMapper.ToListItemResponse).ToArray();
    }

    public async Task<ErrorOr<IReadOnlyCollection<DocumentListItemResponse>>> ListForGroupAsync(
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var groupContext = await groupRepository.GetAsync(
            groupId,
            currentUser.Value.Id,
            trackChanges: false,
            cancellationToken);

        if (groupContext is null || !groupContext.Group.EnsureMember(currentUser.Value.Id))
            return DocumentErrors.GroupNotFound;

        var documents = await documentRepository.ListByGroupAsync(groupId, cancellationToken);
        if (!CanViewAllGroupDocuments(groupContext.Group, currentUser.Value.Id))
        {
            documents = documents
                .Where(document => document.CreatedByUserId == currentUser.Value.Id)
                .ToArray();
        }

        return documents.Select(DocumentMapper.ToListItemResponse).ToArray();
    }

    public async Task<ErrorOr<DocumentDetailsResponse>> GetAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: false, cancellationToken);
        if (context.IsError)
            return context.Errors;

        if (!await CanViewAsync(context.Value, cancellationToken))
            return DocumentErrors.NotFound;

        var snapshot = await ReadSnapshotAsync(context.Value.Document, cancellationToken);
        if (snapshot.IsError)
            return snapshot.Errors;

        var style = await GetDocumentStyleAsync(context.Value.Document, cancellationToken);
        return DocumentMapper.ToDetailsResponse(
            context.Value.Document,
            snapshot.Value.Content,
            snapshot.Value.CommitSha,
            style is null ? null : DocumentMapper.ToStyleResponse(style));
    }

    public async Task<ErrorOr<DocumentFile>> DownloadAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: false, cancellationToken);
        if (context.IsError)
            return context.Errors;
        if (!await CanViewAsync(context.Value, cancellationToken))
            return DocumentErrors.NotFound;

        var storageKey = context.Value.Document.StorageKey;
        if (storageKey is null)
            return DocumentErrors.InvalidStoredContent;

        var storedFile = await documentFileStorage.DownloadAsync(storageKey, cancellationToken);
        if (storedFile.IsError)
            return storedFile.Errors;

        return new DocumentFile(
            storedFile.Value.Content,
            storedFile.Value.ContentType,
            CreateDownloadFileName(context.Value.Document.Title));
    }

    private async Task<ErrorOr<DocumentContext>> GetDocumentContextAsync(
        Guid documentId,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var document = await documentRepository.GetAsync(documentId, trackChanges, cancellationToken);
        return document is null
            ? DocumentErrors.NotFound
            : new DocumentContext(currentUser.Value.Id, document, currentUser.Value.DisplayName);
    }

    private async Task<ErrorOr<T>> SaveAsync<T>(T response, CancellationToken cancellationToken)
    {
        var saveResult = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (!saveResult.IsError)
            return response;

        unitOfWork.ClearTrackedChanges();
        return saveResult.Errors;
    }
}
