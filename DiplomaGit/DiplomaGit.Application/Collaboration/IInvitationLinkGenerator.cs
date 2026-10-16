using ErrorOr;

namespace DiplomaGit.Application.Collaboration;

public interface IInvitationLinkGenerator
{
    ErrorOr<string> Create(Guid invitationId);
}
