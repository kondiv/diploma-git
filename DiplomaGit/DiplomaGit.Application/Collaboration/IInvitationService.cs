using ErrorOr;
using DiplomaGit.Application.Contracts.Invitations.Requests;
using DiplomaGit.Application.Contracts.Invitations.Responses;

namespace DiplomaGit.Application.Collaboration;

public interface IInvitationService
{
    Task<ErrorOr<InvitationResponse>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ErrorOr<InvitationResponse>> SendAsync(Guid groupId, SendInvitationRequest request, CancellationToken cancellationToken = default);

    Task<ErrorOr<InvitationResponse>> ResendAsync(Guid groupId, Guid id, ResendInvitationRequest request, CancellationToken cancellationToken = default);

    Task<ErrorOr<InvitationResponse>> CancelAsync(Guid groupId, Guid id, CancellationToken cancellationToken = default);

    Task<ErrorOr<InvitationResponse>> RespondAsync(Guid id, bool accept, CancellationToken cancellationToken = default);

    Task<ErrorOr<IReadOnlyCollection<InvitationResponse>>> ListGroupAsync(Guid groupId, GetGroupInvitationsRequest request, CancellationToken cancellationToken = default);

    Task<ErrorOr<IReadOnlyCollection<InvitationResponse>>> ListIncomingAsync(CancellationToken cancellationToken = default);
}
