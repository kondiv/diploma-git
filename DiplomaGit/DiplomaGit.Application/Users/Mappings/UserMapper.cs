using System.Security.Cryptography;
using System.Text;
using DiplomaGit.Application.Contracts.Users.Responses;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Domain.Users;
using Riok.Mapperly.Abstractions;

namespace DiplomaGit.Application.Users.Mappings;

[Mapper(
    AutoUserMappings = false,
    RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public static partial class UserMapper
{
    [MapProperty(
        nameof(User.AvatarKey),
        nameof(UserProfile.AvatarVersion),
        Use = nameof(GetAvatarVersion))]
    public static partial UserProfile ToCurrentProfile(User source);

    [MapProperty(
        nameof(User.AvatarKey),
        nameof(PublicUserProfile.AvatarVersion),
        Use = nameof(GetAvatarVersion))]
    public static partial PublicUserProfile ToPublicProfile(User source);

    public static partial CurrentUserResponse ToCurrentResponse(
        UserProfile source,
        string? avatarUrl);

    public static partial PublicUserResponse ToPublicResponse(
        PublicUserProfile source,
        string? avatarUrl);

    private static string? GetAvatarVersion(string? avatarKey)
    {
        if (avatarKey is null)
            return null;

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(avatarKey));
        return Convert.ToHexString(hash.AsSpan(0, 8));
    }
}
