// Проверяет права и сохраняет изменения документа или применяет выбранный стиль.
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
    public async Task<ErrorOr<UpdateDocumentResponse>> UpdateAsync(
        Guid documentId,
        UpdateDocumentRequest request,
        CancellationToken cancellationToken = default)
    {
        var gate = EditLock(documentId);
        await gate.WaitAsync(cancellationToken);
        try { return await UpdateCoreAsync(documentId, request, cancellationToken); }
        finally { gate.Release(); }
    }

    private async Task<ErrorOr<UpdateDocumentResponse>> UpdateCoreAsync(
        Guid documentId, UpdateDocumentRequest request, CancellationToken cancellationToken,
        byte[]? originalContent = null, Action<byte[]>? onSaved = null)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: true, cancellationToken);
        if (context.IsError)
            return context.Errors;

        if (!await CanViewAsync(context.Value, cancellationToken))
            return DocumentErrors.NotFound;
        if (!await CanEditAsync(context.Value, cancellationToken))
            return DocumentErrors.Forbidden;

        request = request with { Content = DocumentBlockIdentity.Ensure(request.Content) };
        if (request.Content.Blocks.Where(block => block.BlockId.HasValue)
            .GroupBy(block => block.BlockId!.Value).Any(group => group.Count() > 1))
            return DocumentErrors.DuplicateBlockIds;
        var requestedStyleId = request.StyleId ?? context.Value.Document.StyleId;
        DocumentStyle? style;
        if (request.StyleId is null || request.StyleId == context.Value.Document.StyleId)
        {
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

        ErrorOr<byte[]> encodedContent;
        var imported = IsImportedDocument(context.Value.Document);
        if (imported)
        {
            if (request.StyleId is not null && request.StyleId != context.Value.Document.StyleId)
                return DocumentErrors.UnsupportedImportedEdit;
            if (originalContent is null)
            {
                var original = await documentFileStorage.DownloadAsync(context.Value.Document.StorageKey!, cancellationToken);
                if (original.IsError) return original.Errors;
                originalContent = original.Value.Content;
            }
            encodedContent = documentContentCodec.UpdateImported(originalContent, request.Content);
        }
        else
        {
            if (request.Content.Blocks.Any(block => block.SourceId is not null || block.FormattingSourceId is not null
                || block.IsReadOnly || block.SourceBookmarks.Count > 0))
                return DocumentErrors.UnsupportedImportedEdit;
            encodedContent = documentContentCodec.Write(request.Content, style?.Definition);
        }
        if (encodedContent.IsError)
            return encodedContent.Errors;

        var newStorageKey = imported
            ? CreateImportedStorageKey(context.Value.Document.Id)
            : CreateStorageKey(context.Value.Document.Id);
        var uploadResult = await documentFileStorage.UploadAsync(
            newStorageKey,
            encodedContent.Value,
            cancellationToken);
        if (uploadResult.IsError)
            return uploadResult.Errors;

        var previousStorageKey = context.Value.Document.StorageKey;
        var requestedTitle = request.Title ?? context.Value.Document.Title;
        context.Value.Document.Update(requestedTitle, requestedStyleId, newStorageKey);

        if (commentRepository is not null)
        {
            var anchoredComments = await commentRepository.ListTrackedAsync(documentId, cancellationToken);
            ReanchorComments(anchoredComments, request.Content,
                (timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime);
        }

        var saveResult = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saveResult.IsError)
        {
            unitOfWork.ClearTrackedChanges();
            await documentFileStorage.DeleteAsync(newStorageKey, cancellationToken);
            return saveResult.Errors;
        }

        if (previousStorageKey is not null)
            await documentFileStorage.DeleteAsync(previousStorageKey, cancellationToken);

        onSaved?.Invoke(encodedContent.Value);
        return new UpdateDocumentResponse
        {
            CommitSha = HashContent(encodedContent.Value),
            UpdatedAtUtc = context.Value.Document.UpdatedAtUtc
        };
    }

    private static void ReanchorComments(
        IReadOnlyCollection<DocumentComment> comments,
        DocumentContent content,
        DateTime now)
    {
        var blocks = content.Blocks.Where(x => x.BlockId.HasValue).ToDictionary(x => x.BlockId!.Value);
        foreach (var comment in comments.Where(x => !x.IsAnchorStale))
        {
            if (!blocks.TryGetValue(comment.BlockId, out var block))
            {
                comment.MarkAnchorStale(now);
                continue;
            }

            if (comment.RangeEnd <= block.Text.Length
                && block.Text.AsSpan(comment.RangeStart, comment.RangeEnd - comment.RangeStart)
                    .SequenceEqual(comment.SelectedTextSnapshot))
                continue;

            var first = block.Text.IndexOf(comment.SelectedTextSnapshot, StringComparison.Ordinal);
            var unique = first >= 0
                && block.Text.IndexOf(comment.SelectedTextSnapshot, first + 1, StringComparison.Ordinal) < 0;
            if (unique)
                comment.Reanchor(first, first + comment.SelectedTextSnapshot.Length, now);
            else
                comment.MarkAnchorStale(now);
        }
    }

    public async Task<ErrorOr<DocumentDetailsResponse>> ApplyStyleAsync(
        Guid documentId,
        ApplyDocumentStyleRequest request,
        CancellationToken cancellationToken = default)
    {
        var gate = EditLock(documentId);
        await gate.WaitAsync(cancellationToken);
        try { return await ApplyStyleCoreAsync(documentId, request, cancellationToken); }
        finally { gate.Release(); }
    }

    private async Task<ErrorOr<DocumentDetailsResponse>> ApplyStyleCoreAsync(
        Guid documentId, ApplyDocumentStyleRequest request, CancellationToken cancellationToken)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: true, cancellationToken);
        if (context.IsError)
            return context.Errors;
        if (!await CanViewAsync(context.Value, cancellationToken))
            return DocumentErrors.NotFound;
        if (!await CanEditAsync(context.Value, cancellationToken))
            return DocumentErrors.Forbidden;

        if (IsImportedDocument(context.Value.Document))
            return DocumentErrors.UnsupportedImportedEdit;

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
            HashContent(encoded.Value),
            DocumentMapper.ToStyleResponse(style.Value));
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
}
