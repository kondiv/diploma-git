using DiplomaGit.Application.Collaboration;
using Microsoft.Extensions.Options;
using ErrorOr;

namespace DiplomaGit.Infrastructure.Invitations;

public sealed class InvitationLinkGenerator(IOptions<InvitationLinkOptions> options) : IInvitationLinkGenerator
{
    public ErrorOr<string> Create(Guid invitationId)
    {
        if (invitationId == Guid.Empty)
            return InvitationErrors.InvalidLinkId;

        if (!InvitationLinkOptions.IsValid(options.Value.PublicAppUrl))
            return InvitationErrors.InvalidLinkConfiguration;

        var baseUrl = new Uri(options.Value.PublicAppUrl.TrimEnd('/') + "/", UriKind.Absolute);
        return new Uri(baseUrl, $"invitations/{invitationId:D}").AbsoluteUri;
    }
}
