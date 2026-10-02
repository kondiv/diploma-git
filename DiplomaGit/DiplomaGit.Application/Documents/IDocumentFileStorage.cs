using ErrorOr;

namespace DiplomaGit.Application.Documents;

public interface IDocumentFileStorage
{
    Task<ErrorOr<Success>> UploadAsync(
        string key,
        byte[] content,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<StoredDocumentFile>> DownloadAsync(
        string key,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<Success>> DeleteAsync(
        string key,
        CancellationToken cancellationToken = default);
}
