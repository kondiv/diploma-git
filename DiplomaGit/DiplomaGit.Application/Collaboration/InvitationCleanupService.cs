using DiplomaGit.Application.Common.Interfaces;
using ErrorOr;
using DiplomaGit.Domain.Notifications;

namespace DiplomaGit.Application.Collaboration;

/// <summary>Удаляет истёкшие ожидающие приглашения, сохраняя историю завершённых операций.</summary>
public sealed class InvitationCleanupService(
    IInvitationRepository invitations,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IInvitationCleanupService
{
    public Task<ErrorOr<int>> DeleteExpiredAsync(CancellationToken cancellationToken = default) =>
        unitOfWork.ExecuteAsync<int>(async () =>
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            var expiredInvitations = await invitations.ListExpiredAsync(utcNow, 100, cancellationToken);

            foreach (var invitation in expiredInvitations)
            {
                if (invitation.RecipientUserId.HasValue)
                {
                    var notification = await notifications.GetNotificationAsync(
                        invitation.RecipientUserId.Value,
                        InvitationType.GroupInvitation.ToString(),
                        invitation.Id,
                        cancellationToken);

                    notification?.MarkRead(utcNow);
                }

                invitations.Remove(invitation);
            }

            return expiredInvitations.Count;
        }, cancellationToken);
}
