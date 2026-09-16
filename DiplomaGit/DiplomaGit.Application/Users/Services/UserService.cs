using System.Security.Cryptography;
using System.Text;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Users.Errors;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Domain.Users;
using ErrorOr;

namespace DiplomaGit.Application.Users.Services;

public sealed class UserService(
    ICurrentUserProvider currentUserProvider,
    IUserRepository userRepository,
    IAvatarStorage avatarStorage,
    IUnitOfWork unitOfWork) : IUserService
{
    public const long MaxAvatarSizeBytes = 5 * 1024 * 1024;

    public async Task<ErrorOr<UserProfile>> GetCurrentAsync(
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        return currentUser.IsError
            ? currentUser.Errors
            : MapCurrent(currentUser.Value);
    }

    public async Task<ErrorOr<PublicUserProfile>> GetByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var authenticationResult = await currentUserProvider.GetAsync(cancellationToken);
        if (authenticationResult.IsError)
            return authenticationResult.Errors;

        if (authenticationResult.Value.Id == userId)
            return MapPublic(authenticationResult.Value);

        var user = await userRepository.GetByIdAsync(
            userId,
            trackChanges: false,
            cancellationToken);

        return user is null
            ? UserErrors.NotFound(userId)
            : MapPublic(user);
    }

    public async Task<ErrorOr<UserProfile>> ChangeDisplayNameAsync(
        string displayName,
        CancellationToken cancellationToken = default)
    {
        var validationResult = UserInputValidator.ValidateDisplayName(displayName);
        if (validationResult.IsError)
            return validationResult.Errors;

        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var user = currentUser.Value;
        if (!user.ChangeDisplayName(displayName))
            return MapCurrent(user);

        var saveResult = await unitOfWork.SaveChangesAsync(cancellationToken);
        return saveResult.IsError
            ? saveResult.Errors
            : MapCurrent(user);
    }

    public async Task<ErrorOr<UserProfile>> UploadAvatarAsync(
        byte[] content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var formatResult = ValidateAvatar(content, contentType);
        if (formatResult.IsError)
            return formatResult.Errors;

        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var user = currentUser.Value;
        var format = formatResult.Value;
        var newAvatarKey = $"users/{user.Id:D}/avatars/{Guid.CreateVersion7():D}.{format.Extension}";
        var oldAvatarKey = user.AvatarKey;

        var uploadResult = await avatarStorage.UploadAsync(
            newAvatarKey,
            content,
            format.ContentType,
            cancellationToken);

        if (uploadResult.IsError)
            return uploadResult.Errors;

        user.SetAvatar(newAvatarKey);
        var saveResult = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saveResult.IsError)
        {
            await avatarStorage.DeleteAsync(newAvatarKey, CancellationToken.None);
            return saveResult.Errors;
        }

        if (oldAvatarKey is not null)
            await avatarStorage.DeleteAsync(oldAvatarKey, CancellationToken.None);

        return MapCurrent(user);
    }

    public async Task<ErrorOr<Deleted>> DeleteAvatarAsync(
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var user = currentUser.Value;
        var avatarKey = user.AvatarKey;
        if (!user.RemoveAvatar())
            return Result.Deleted;

        var saveResult = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saveResult.IsError)
            return saveResult.Errors;

        await avatarStorage.DeleteAsync(avatarKey!, CancellationToken.None);
        return Result.Deleted;
    }

    public async Task<ErrorOr<AvatarFile>> GetAvatarAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var authenticationResult = await currentUserProvider.GetAsync(cancellationToken);
        if (authenticationResult.IsError)
            return authenticationResult.Errors;

        var user = authenticationResult.Value.Id == userId
            ? authenticationResult.Value
            : await userRepository.GetByIdAsync(
                userId,
                trackChanges: false,
                cancellationToken);

        if (user is null)
            return UserErrors.NotFound(userId);

        return user.AvatarKey is null
            ? UserErrors.AvatarNotFound(userId)
            : await avatarStorage.DownloadAsync(user.AvatarKey, cancellationToken);
    }

    private static ErrorOr<AvatarFormat> ValidateAvatar(byte[] content, string contentType)
    {
        if (content.Length == 0)
            return UserErrors.EmptyAvatar;

        if (content.LongLength > MaxAvatarSizeBytes)
            return UserErrors.AvatarTooLarge(MaxAvatarSizeBytes);

        // Content-Type is supplied by the client and cannot prove that the payload is an image.
        var detectedFormat = DetectAvatarFormatFromSignature(content);
        if (detectedFormat is null
            || !string.Equals(detectedFormat.ContentType, contentType, StringComparison.OrdinalIgnoreCase))
        {
            return UserErrors.UnsupportedAvatarFormat;
        }

        return detectedFormat;
    }

    private static AvatarFormat? DetectAvatarFormatFromSignature(ReadOnlySpan<byte> content)
    {
        if (content.Length >= 8
            && content[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return new AvatarFormat("png", "image/png");
        }

        if (content.Length >= 3
            && content[0] == 0xFF
            && content[1] == 0xD8
            && content[2] == 0xFF)
        {
            return new AvatarFormat("jpg", "image/jpeg");
        }

        if (content.Length >= 12
            && content[..4].SequenceEqual("RIFF"u8)
            && content.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return new AvatarFormat("webp", "image/webp");
        }

        return null;
    }

    private static UserProfile MapCurrent(User user) => new(
        user.Id,
        user.Username,
        user.DisplayName,
        user.Email,
        user.EmailVerified,
        GetAvatarVersion(user.AvatarKey),
        user.CreatedAtUtc,
        user.UpdatedAtUtc);

    private static PublicUserProfile MapPublic(User user) => new(
        user.Id,
        user.Username,
        user.DisplayName,
        GetAvatarVersion(user.AvatarKey));

    private static string? GetAvatarVersion(string? avatarKey)
    {
        if (avatarKey is null)
            return null;

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(avatarKey));
        return Convert.ToHexString(hash.AsSpan(0, 8));
    }

    private sealed record AvatarFormat(string Extension, string ContentType);
}
