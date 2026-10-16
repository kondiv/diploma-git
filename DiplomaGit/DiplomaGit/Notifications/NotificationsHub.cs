using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Users.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace DiplomaGit.Notifications;

/// <summary>Подписывает соединение на личные уведомления по локальному ID из проверенной OIDC-идентичности.</summary>
[Authorize]
public sealed class NotificationsHub(
    ICurrentUserProvider currentUserProvider,
    IInvitationService invitationService) : Hub
{
    public static string UserGroup(Guid userId) => $"notifications:{userId}";

    public override async Task OnConnectedAsync()
    {
        var cancellationToken = Context.ConnectionAborted;
        var user = await currentUserProvider.GetAsync(cancellationToken);
        if (user.IsError)
        {
            Context.Abort();
            return;
        }

        // The server selects the recipient group. Clients cannot subscribe to another account.
        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            UserGroup(user.Value.Id),
            cancellationToken);

        // Bind older email invitations after the user's confirmed profile has been synchronized.
        var incomingInvitations = await invitationService.ListIncomingAsync(cancellationToken);
        if (incomingInvitations.IsError)
        {
            Context.Abort();
            return;
        }

        await base.OnConnectedAsync();
    }
}
