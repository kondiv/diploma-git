namespace DiplomaGit.Domain.Users;

public static class UserConstraints
{
    public const int IdentityIssuerMaxLength = 500;

    public const int IdentitySubjectMaxLength = 255;

    public const int UsernameMaxLength = 255;

    public const int DisplayNameMaxLength = 200;

    public const int EmailMaxLength = 320;

    public const int AvatarKeyMaxLength = 500;
}
