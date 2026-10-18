namespace DiplomaGit.Application.Users.Mappings;

public static class UserAvatarUrl
{
    public static string? Create(Guid userId, string? avatarVersion) => avatarVersion is null
        ? null
        : $"/api/v1/users/{userId:D}/avatar?v={avatarVersion}&cache=2";
}
