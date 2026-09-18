namespace DiplomaGit.Application.Users.Models;

public sealed record PublicUserProfile(
    Guid Id,
    string Username,
    string DisplayName,
    string? AvatarVersion);
