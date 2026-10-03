namespace DiplomaGit.Application.Users.Models;

public sealed record UserProfile(
    Guid Id,
    string Username,
    string DisplayName,
    string? Email,
    bool EmailVerified,
    string? AvatarVersion,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
