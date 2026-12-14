using ErrorOr;

namespace DiplomaGit.Application.Documents;

// История не зависит от ключей временных файлов редактора в S3.
public interface IDocumentVersionStore
{
    Task<ErrorOr<IReadOnlyList<StoredDocumentVersion>>> ListAsync(
        Guid documentId, CancellationToken cancellationToken);

    Task<ErrorOr<StoredDocumentVersion>> AppendAsync(
        DocumentRevision revision, byte[] content, string? expectedHead, CancellationToken cancellationToken);

    Task<ErrorOr<byte[]>> ReadAsync(
        Guid documentId, string versionId, CancellationToken cancellationToken);
}

public sealed record StoredDocumentVersion(string Id, int Number, DocumentRevision Revision);

public sealed record DocumentRevision(
    Guid DocumentId,
    Guid AuthorId,
    string AuthorName,
    DateTime CreatedAtUtc,
    string Message,
    string Sha256,
    long SizeBytes);
