namespace DiplomaGit.Infrastructure.Invitations;

public sealed class InvitationLinkOptions
{
    public const string SectionName = "Invitations";
    public string PublicAppUrl { get; set; } = string.Empty;

    public static bool IsValid(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && !string.IsNullOrEmpty(uri.Host)
        && string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);
}
