using DiplomaGit.Application.Users.Models;
using ErrorOr;

namespace DiplomaGit.Application.Users.Interfaces;

public interface IAvatarStorage
{
    Task<ErrorOr<Success>> UploadAsync(
        string key,
        byte[] content,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<AvatarFile>> DownloadAsync(
        string key,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<Success>> DeleteAsync(
        string key,
        CancellationToken cancellationToken = default);
}
