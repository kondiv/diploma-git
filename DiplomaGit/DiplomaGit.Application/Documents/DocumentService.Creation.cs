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

public sealed partial class DocumentService
{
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
        var content = DocumentBlockIdentity.Ensure(
            initialContent ?? DiplomaGit.Application.Documents.DocumentContentFactory.AcademicDraft());
        var encodedContent = documentContentCodec.Write(content, style?.Definition);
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
}
