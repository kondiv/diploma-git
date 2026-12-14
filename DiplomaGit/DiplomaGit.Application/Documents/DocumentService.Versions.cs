using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public sealed partial class DocumentService
{
    public async Task<ErrorOr<DocumentHistoryResponse>> ListVersionsAsync(
        Guid documentId, CancellationToken cancellationToken = default)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: false, cancellationToken);
        if (context.IsError) return context.Errors;
        if (!await CanViewAsync(context.Value, cancellationToken)) return DocumentErrors.NotFound;
        if (versionStore is null) return DocumentErrors.HistoryUnavailable;

        var snapshot = await ReadSnapshotAsync(context.Value.Document, cancellationToken);
        if (snapshot.IsError) return snapshot.Errors;
        var versions = await versionStore.ListAsync(documentId, cancellationToken);
        if (versions.IsError) return versions.Errors;

        var current = snapshot.Value.CommitSha;
        return new DocumentHistoryResponse(
            versions.Value.Select(v => ToResponse(v, current)).ToArray(),
            await CanEditAsync(context.Value, cancellationToken), current);
    }

    public async Task<ErrorOr<DocumentVersionResponse>> CreateVersionAsync(
        Guid documentId, CreateDocumentVersionRequest request, CancellationToken cancellationToken = default)
    {
        // Та же блокировка, что у команд редактора: версия фиксирует ровно проверенные байты.
        var gate = EditLock(documentId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var context = await GetDocumentContextAsync(documentId, trackChanges: false, cancellationToken);
            if (context.IsError) return context.Errors;
            if (!await CanViewAsync(context.Value, cancellationToken)) return DocumentErrors.NotFound;
            if (!await CanEditAsync(context.Value, cancellationToken)) return DocumentErrors.Forbidden;
            if (versionStore is null) return DocumentErrors.HistoryUnavailable;

            var message = request.Message?.Trim();
            if (string.IsNullOrEmpty(message) || message.Length > 200 || message.Any(char.IsControl))
                return Error.Validation("Documents.VersionMessage", "Введите описание версии в одну строку (до 200 символов).");

            var snapshot = await ReadSnapshotAsync(context.Value.Document, cancellationToken);
            if (snapshot.IsError) return snapshot.Errors;
            if (snapshot.Value.CommitSha != request.ExpectedSha256) return DocumentErrors.StaleVersion;
            if (snapshot.Value.FileContent is not { Length: > 0 } content) return DocumentErrors.InvalidStoredContent;

            var revision = new DocumentRevision(documentId, context.Value.CurrentUserId,
                context.Value.DisplayName, (timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime,
                message, snapshot.Value.CommitSha, content.LongLength);
            var result = await versionStore.AppendAsync(revision, content, request.ExpectedHead, cancellationToken);
            return result.IsError ? result.Errors : ToResponse(result.Value, revision.Sha256);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<ErrorOr<DocumentFile>> DownloadVersionAsync(
        Guid documentId, string versionId, CancellationToken cancellationToken = default)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: false, cancellationToken);
        if (context.IsError) return context.Errors;
        if (!await CanViewAsync(context.Value, cancellationToken)) return DocumentErrors.NotFound;
        if (versionStore is null) return DocumentErrors.HistoryUnavailable;
        if (versionId.Length != 40 || !versionId.All(char.IsAsciiHexDigit)) return DocumentErrors.VersionNotFound;

        var bytes = await versionStore.ReadAsync(documentId, versionId, cancellationToken);
        if (bytes.IsError) return bytes.Errors;
        return new DocumentFile(bytes.Value,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            CreateDownloadFileName($"{context.Value.Document.Title}-{versionId[..8]}"));
    }

    public async Task<ErrorOr<DocumentContent>> PreviewVersionAsync(
        Guid documentId, string versionId, CancellationToken cancellationToken = default)
    {
        var version = await DownloadVersionAsync(documentId, versionId, cancellationToken);
        return version.IsError ? version.Errors : documentContentCodec.Read(version.Value.Content);
    }

    private static DocumentVersionResponse ToResponse(StoredDocumentVersion stored, string currentSha256)
    {
        var v = stored.Revision;
        return new DocumentVersionResponse(stored.Id, stored.Number, v.CreatedAtUtc, v.AuthorName,
            v.Sha256, v.SizeBytes, v.Sha256 == currentSha256, v.Message);
    }
}
