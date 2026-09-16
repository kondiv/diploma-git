using DiplomaGit.Application.Users.Models;
using ErrorOr;

namespace DiplomaGit.Application.Users.Interfaces;

public interface IUserService
{
    Task<ErrorOr<UserProfile>> GetCurrentAsync(CancellationToken cancellationToken = default);

    Task<ErrorOr<PublicUserProfile>> GetByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<UserProfile>> ChangeDisplayNameAsync(
        string displayName,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<UserProfile>> UploadAvatarAsync(
        byte[] content,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<Deleted>> DeleteAvatarAsync(CancellationToken cancellationToken = default);

    Task<ErrorOr<AvatarFile>> GetAvatarAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
