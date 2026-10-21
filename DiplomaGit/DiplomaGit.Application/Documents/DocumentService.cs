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

public sealed class DocumentService(
    ICurrentUserProvider currentUserProvider,
    IDocumentRepository documentRepository,
    IGroupRepository groupRepository,
    IDocumentFileStorage documentFileStorage,
    IDocumentContentCodec documentContentCodec,
    IUnitOfWork unitOfWork,
    IDocumentTemplateRepository templates) : IDocumentService
{
    private static readonly TimeSpan ShareLinkLifetime = TimeSpan.FromDays(7);

    public async Task<ErrorOr<DocumentResponse>> CreateAsync(
        CreateDocumentRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        if (request.TemplateId is not null)
            return await CreateFromTemplateAsync(request, currentUser.Value.Id, null, cancellationToken);

        var style = await GetAllowedStyleAsync(
            request.StyleId,
            currentUser.Value.Id,
            groupId: null,
            cancellationToken);
        if (style.IsError)
            return style.Errors;

        var document = Document.CreateDraft(request.Title, currentUser.Value.Id, request.StyleId);
        return await CreateDocumentAsync(document, style.Value, cancellationToken);
    }

    public async Task<ErrorOr<DocumentResponse>> CreateForGroupAsync(
        Guid groupId,
        CreateDocumentRequest request,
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

        if (request.TemplateId is not null)
            return await CreateFromTemplateAsync(request, currentUser.Value.Id, groupId, cancellationToken);

        var style = await GetAllowedStyleAsync(
            request.StyleId,
            currentUser.Value.Id,
            groupId,
            cancellationToken);
        if (style.IsError)
            return style.Errors;

        var document = Document.CreateGroupDraft(
            request.Title,
            groupId,
            currentUser.Value.Id,
            request.StyleId);

        return await CreateDocumentAsync(document, style.Value, cancellationToken);
    }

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

        var content = await ReadContentAsync(context.Value.Document, cancellationToken);
        if (content.IsError)
            return content.Errors;

        var style = await GetDocumentStyleAsync(context.Value.Document, cancellationToken);
        return DocumentMapper.ToDetailsResponse(
            context.Value.Document,
            content.Value,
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

    public async Task<ErrorOr<UpdateDocumentResponse>> UpdateAsync(
        Guid documentId,
        UpdateDocumentRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: true, cancellationToken);
        if (context.IsError)
            return context.Errors;

        if (!await CanViewAsync(context.Value, cancellationToken))
            return DocumentErrors.NotFound;
        if (!await CanEditAsync(context.Value, cancellationToken))
            return DocumentErrors.Forbidden;

        var requestedStyleId = request.StyleId ?? context.Value.Document.StyleId;
        DocumentStyle? style;
        if (request.StyleId is null || request.StyleId == context.Value.Document.StyleId)
        {
            // Editors may keep an owner's assigned personal style even though they
            // cannot select that style for another document themselves.
            style = await GetDocumentStyleAsync(context.Value.Document, cancellationToken);
        }
        else
        {
            var styleResult = await GetAllowedStyleAsync(
                request.StyleId,
                context.Value.CurrentUserId,
                context.Value.Document.GroupId,
                cancellationToken);
            if (styleResult.IsError)
                return styleResult.Errors;
            style = styleResult.Value;
        }

        var encodedContent = documentContentCodec.Write(request.Content, style?.Definition);
        if (encodedContent.IsError)
            return encodedContent.Errors;

        var newStorageKey = CreateStorageKey(context.Value.Document.Id);
        var uploadResult = await documentFileStorage.UploadAsync(
            newStorageKey,
            encodedContent.Value,
            cancellationToken);
        if (uploadResult.IsError)
            return uploadResult.Errors;

        var previousStorageKey = context.Value.Document.StorageKey;
        var requestedTitle = request.Title ?? context.Value.Document.Title;
        context.Value.Document.Update(requestedTitle, requestedStyleId, newStorageKey);

        var saveResult = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saveResult.IsError)
        {
            unitOfWork.ClearTrackedChanges();
            await documentFileStorage.DeleteAsync(newStorageKey, cancellationToken);
            return saveResult.Errors;
        }

        if (previousStorageKey is not null)
            await documentFileStorage.DeleteAsync(previousStorageKey, cancellationToken);

        return new UpdateDocumentResponse
        {
            UpdatedAtUtc = context.Value.Document.UpdatedAtUtc
        };
    }

    public async Task<ErrorOr<DocumentDetailsResponse>> ApplyStyleAsync(
        Guid documentId,
        ApplyDocumentStyleRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: true, cancellationToken);
        if (context.IsError)
            return context.Errors;
        if (!await CanViewAsync(context.Value, cancellationToken))
            return DocumentErrors.NotFound;
        if (!await CanEditAsync(context.Value, cancellationToken))
            return DocumentErrors.Forbidden;

        var style = await GetAllowedStyleAsync(
            request.StyleId,
            context.Value.CurrentUserId,
            context.Value.Document.GroupId,
            cancellationToken);
        if (style.IsError || style.Value is null)
            return DocumentErrors.StyleNotFound;

        var content = await ReadContentAsync(context.Value.Document, cancellationToken);
        if (content.IsError)
            return content.Errors;

        var encoded = documentContentCodec.Write(content.Value, style.Value.Definition);
        if (encoded.IsError)
            return encoded.Errors;

        var newStorageKey = CreateStorageKey(context.Value.Document.Id);
        var uploaded = await documentFileStorage.UploadAsync(
            newStorageKey,
            encoded.Value,
            cancellationToken);
        if (uploaded.IsError)
            return uploaded.Errors;

        var previousStorageKey = context.Value.Document.StorageKey;
        context.Value.Document.Update(
            context.Value.Document.Title,
            style.Value.Id,
            newStorageKey);

        var saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsError)
        {
            unitOfWork.ClearTrackedChanges();
            await documentFileStorage.DeleteAsync(newStorageKey, cancellationToken);
            return saved.Errors;
        }

        if (previousStorageKey is not null)
            await documentFileStorage.DeleteAsync(previousStorageKey, cancellationToken);

        return DocumentMapper.ToDetailsResponse(
            context.Value.Document,
            content.Value,
            DocumentMapper.ToStyleResponse(style.Value));
    }

    public async Task<ErrorOr<Deleted>> DeleteAsync(
        Guid documentId,
        CancellationToken cancellationToken = default) =>
        await DeleteAsync(documentId, expectedGroupId: null, cancellationToken);

    public async Task<ErrorOr<Deleted>> DeleteForGroupAsync(
        Guid groupId,
        Guid documentId,
        CancellationToken cancellationToken = default) =>
        await DeleteAsync(documentId, groupId, cancellationToken);

    private async Task<ErrorOr<Deleted>> DeleteAsync(
        Guid documentId,
        Guid? expectedGroupId,
        CancellationToken cancellationToken)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: true, cancellationToken);
        if (context.IsError)
            return context.Errors;

        var document = context.Value.Document;
        if (expectedGroupId is not null && document.GroupId != expectedGroupId)
            return DocumentErrors.NotFound;

        if (document.GroupId is null)
        {
            if (expectedGroupId is not null)
                return DocumentErrors.NotFound;
            if (document.CreatedByUserId != context.Value.CurrentUserId)
                return DocumentErrors.NotFound;
        }
        else
        {
            var groupContext = await groupRepository.GetAsync(
                document.GroupId.Value,
                context.Value.CurrentUserId,
                trackChanges: false,
                cancellationToken);

            if (groupContext is null || !groupContext.Group.EnsureMember(context.Value.CurrentUserId))
                return DocumentErrors.NotFound;
            var ownsDocument = document.CreatedByUserId == context.Value.CurrentUserId;
            if (!ownsDocument && !groupContext.Group.EnsureCanManage(context.Value.CurrentUserId))
                return DocumentErrors.Forbidden;
        }

        var storageKey = document.StorageKey;
        documentRepository.Remove(document);
        var deleteResult = await SaveAsync(Result.Deleted, cancellationToken);
        if (!deleteResult.IsError && storageKey is not null)
            await documentFileStorage.DeleteAsync(storageKey, cancellationToken);

        return deleteResult;
    }

    public async Task<ErrorOr<IReadOnlyCollection<DocumentUserAccessResponse>>> ListDocumentUsersAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: false, cancellationToken);
        if (context.IsError)
            return context.Errors;
        if (context.Value.Document.CreatedByUserId != context.Value.CurrentUserId)
            return DocumentErrors.NotFound;
        if (context.Value.Document.GroupId is not null)
            return DocumentErrors.PersonalAccessOnly;

        return (await documentRepository.ListDocumentUsersAsync(
            documentId,
            context.Value.CurrentUserId,
            cancellationToken)).ToErrorOr();
    }

    public async Task<ErrorOr<CreateDocumentShareLinkResult>> CreateShareLinkAsync(
        Guid documentId,
        CreateDocumentShareLinkRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: false, cancellationToken);
        if (context.IsError)
            return context.Errors;
        if (context.Value.Document.CreatedByUserId != context.Value.CurrentUserId)
            return DocumentErrors.NotFound;
        if (context.Value.Document.GroupId is not null)
            return DocumentErrors.PersonalAccessOnly;

        var token = CreateToken();
        var expiresAtUtc = DateTime.UtcNow.Add(ShareLinkLifetime);
        var shareLink = DocumentShareLink.Create(
            documentId,
            context.Value.CurrentUserId,
            HashToken(token),
            request.Permission,
            expiresAtUtc);

        documentRepository.AddShareLink(shareLink);

        return await SaveAsync(
            new CreateDocumentShareLinkResult(
                shareLink.Id,
                documentId,
                request.Permission,
                token,
                expiresAtUtc),
            cancellationToken);
    }

    public async Task<ErrorOr<DocumentShareLinkClaimResponse>> ClaimShareLinkAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
            return DocumentErrors.ShareLinkNotFound;

        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var shareLink = await documentRepository.GetShareLinkByTokenHashAsync(
            HashToken(token),
            trackChanges: true,
            cancellationToken);

        if (shareLink is null || shareLink.IsClaimed || shareLink.ExpiresAtUtc <= DateTime.UtcNow)
            return DocumentErrors.ShareLinkNotFound;
        if (shareLink.CreatedByUserId == currentUser.Value.Id)
            return DocumentErrors.CannotClaimOwnShareLink;

        var document = await documentRepository.GetAsync(
            shareLink.DocumentId,
            trackChanges: false,
            cancellationToken);

        if (document is null || document.GroupId is not null)
            return DocumentErrors.ShareLinkNotFound;

        var userAccess = await documentRepository.GetUserAccessAsync(
            document.Id,
            currentUser.Value.Id,
            trackChanges: true,
            cancellationToken);

        if (userAccess is null)
        {
            userAccess = DocumentUserAccess.Create(
                currentUser.Value.Id,
                document.Id,
                shareLink.Permission);
            documentRepository.AddUserAccess(userAccess);
        }
        else
        {
            userAccess.Grant(shareLink.Permission);
        }

        shareLink.Claim(currentUser.Value.Id);

        return await SaveAsync(
            new DocumentShareLinkClaimResponse
            {
                DocumentId = document.Id,
                Permission = shareLink.Permission,
                ClaimedAtUtc = shareLink.ClaimedAtUtc!.Value
            },
            cancellationToken);
    }

    private async Task<bool> CanViewAsync(
        DocumentContext context,
        CancellationToken cancellationToken)
    {
        if (context.Document.GroupId is null)
        {
            if (context.Document.CreatedByUserId == context.CurrentUserId)
                return true;

            return await documentRepository.HasUserAccessAsync(
                context.Document.Id,
                context.CurrentUserId,
                permission: null,
                cancellationToken);
        }

        var groupContext = await groupRepository.GetAsync(
            context.Document.GroupId.Value,
            context.CurrentUserId,
            trackChanges: false,
            cancellationToken);

        if (groupContext is null || !groupContext.Group.EnsureMember(context.CurrentUserId))
            return false;

        return context.Document.CreatedByUserId == context.CurrentUserId
            || CanViewAllGroupDocuments(groupContext.Group, context.CurrentUserId);
    }

    private async Task<bool> CanEditAsync(
        DocumentContext context,
        CancellationToken cancellationToken)
    {
        if (context.Document.GroupId is null)
        {
            if (context.Document.CreatedByUserId == context.CurrentUserId)
                return true;

            return await documentRepository.HasUserAccessAsync(
                context.Document.Id,
                context.CurrentUserId,
                DocumentAccessLevel.Edit,
                cancellationToken);
        }

        var groupContext = await groupRepository.GetAsync(
            context.Document.GroupId.Value,
            context.CurrentUserId,
            trackChanges: false,
            cancellationToken);

        return groupContext is not null
            && groupContext.Group.EnsureMember(context.CurrentUserId)
            && (context.Document.CreatedByUserId == context.CurrentUserId
                || groupContext.Group.EnsureCanManage(context.CurrentUserId));
    }

    private static bool CanViewAllGroupDocuments(Group group, Guid userId)
    {
        if (group.EnsureCanManage(userId) || group.MembersCanViewDocuments)
            return true;

        return group.Members.Any(member =>
            member.UserId == userId && member.Role == GroupRole.Reviewer);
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
            : new DocumentContext(currentUser.Value.Id, document);
    }

    private async Task<ErrorOr<T>> SaveAsync<T>(T response, CancellationToken cancellationToken)
    {
        var saveResult = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (!saveResult.IsError)
            return response;

        unitOfWork.ClearTrackedChanges();
        return saveResult.Errors;
    }

    private async Task<ErrorOr<DocumentResponse>> CreateFromTemplateAsync(
        CreateDocumentRequest request, Guid userId, Guid? groupId, CancellationToken cancellationToken)
    {
        var template = await templates.GetAsync(request.TemplateId!.Value, false, cancellationToken);
        if (template is null || (groupId is { } group
            ? template.GroupId != group
            : !template.IsSystem && (template.GroupId is not null || template.CreatedByUserId != userId)))
            return DocumentErrors.TemplateNotFound;
        var styleId = request.StyleId ?? template.StyleId;
        var style = await GetAllowedStyleAsync(styleId, userId, groupId, cancellationToken);
        if (style.IsError) return style.Errors;
        var document = groupId is { } id
            ? Document.CreateGroupDraft(request.Title, id, userId, styleId)
            : Document.CreateDraft(request.Title, userId, styleId);
        document.InitializeTemplate(template);
        return await CreateDocumentAsync(document, style.Value, cancellationToken, DocumentContentFactory.FromTemplate(template.Structure));
    }

    private async Task<ErrorOr<DocumentResponse>> CreateDocumentAsync(
        Document document,
        DocumentStyle? style,
        CancellationToken cancellationToken,
        DocumentContent? initialContent = null)
    {
        var encodedContent = documentContentCodec.Write(
            initialContent ?? DiplomaGit.Application.Documents.DocumentContentFactory.AcademicDraft(),
            style?.Definition);
        if (encodedContent.IsError)
            return encodedContent.Errors;

        var storageKey = CreateStorageKey(document.Id);
        var uploadResult = await documentFileStorage.UploadAsync(
            storageKey,
            encodedContent.Value,
            cancellationToken);
        if (uploadResult.IsError)
            return uploadResult.Errors;

        document.AttachContent(storageKey);
        documentRepository.Add(document);

        var saveResult = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (!saveResult.IsError)
            return DocumentMapper.ToResponse(document);

        unitOfWork.ClearTrackedChanges();
        await documentFileStorage.DeleteAsync(storageKey, cancellationToken);
        return saveResult.Errors;
    }

    private async Task<DocumentStyle?> GetDocumentStyleAsync(
        Document document,
        CancellationToken cancellationToken) =>
        document.StyleId is { } styleId
            ? await documentRepository.GetStyleAsync(styleId, trackChanges: false, cancellationToken)
            : null;

    private async Task<ErrorOr<DocumentStyle?>> GetAllowedStyleAsync(
        Guid? styleId,
        Guid currentUserId,
        Guid? groupId,
        CancellationToken cancellationToken)
    {
        if (styleId is null)
            return (DocumentStyle?)null;

        var style = await documentRepository.GetStyleAsync(
            styleId.Value,
            trackChanges: false,
            cancellationToken);
        if (style is null)
            return DocumentErrors.StyleNotFound;

        var allowed = style.IsSystem
            || groupId is { } selectedGroupId && style.GroupId == selectedGroupId
            || groupId is null
                && style.GroupId is null
                && style.CreatedByUserId == currentUserId;

        return allowed ? style : DocumentErrors.StyleNotFound;
    }

    private async Task<ErrorOr<DocumentContent>> ReadContentAsync(
        Document document,
        CancellationToken cancellationToken)
    {
        if (document.StorageKey is null)
            return new DocumentContent();

        var storedFile = await documentFileStorage.DownloadAsync(
            document.StorageKey,
            cancellationToken);
        return storedFile.IsError
            ? storedFile.Errors
            : documentContentCodec.Read(storedFile.Value.Content);
    }

    private static string CreateStorageKey(Guid documentId) =>
        $"documents/{documentId:N}/{Guid.CreateVersion7():N}.docx";

    private static string CreateDownloadFileName(string title)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var safeTitle = new string(title
            .Select(character => invalidCharacters.Contains(character) ? '_' : character)
            .ToArray());
        return $"{safeTitle}.docx";
    }

    private static string CreateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));


}

