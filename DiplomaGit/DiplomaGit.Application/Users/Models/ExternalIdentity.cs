namespace DiplomaGit.Application.Users.Models;

public sealed record ExternalIdentity(
    string Issuer,
    string Subject,
    string Username,
    string? Email,
    bool EmailVerified);
