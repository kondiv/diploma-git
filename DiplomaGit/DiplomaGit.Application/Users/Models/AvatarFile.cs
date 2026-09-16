namespace DiplomaGit.Application.Users.Models;

public sealed record AvatarFile(
    byte[] Content,
    string ContentType,
    string EntityTag);
