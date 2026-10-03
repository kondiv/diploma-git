namespace DiplomaGit.Application.Contracts.Users.Responses;

public sealed record PublicUserResponse(
    Guid Id,
    string Username,
    string DisplayName,
    string? AvatarUrl);
