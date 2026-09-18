namespace DiplomaGit.Application.Contracts.Users.Responses;

public sealed record CurrentUserResponse(
    Guid Id,
    string Username,
    string DisplayName,
    string? Email,
    bool EmailVerified,
    string? AvatarUrl,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);
