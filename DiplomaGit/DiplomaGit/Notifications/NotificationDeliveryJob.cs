using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Common.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Quartz;

namespace DiplomaGit.Notifications;

/// <summary>Доставляет сохранённые изменения журнала онлайн-получателям через SignalR.</summary>
[DisallowConcurrentExecution]
public sealed class NotificationDeliveryJob(
    INotificationRepository notifications,
    IUnitOfWork transactions,
    IHubContext<NotificationsHub> hub) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var cancellationToken = context.CancellationToken;
        var result = await transactions.ExecuteAsync<int>(async () =>
        {
            var pending = await notifications.ListPendingDeliveryAsync(100, cancellationToken);

            foreach (var notification in pending)
            {
                await hub.Clients.Group(NotificationsHub.UserGroup(notification.UserId))
                    .SendAsync(
                        "NotificationChanged",
                        CollaborationMapper.ToNotificationResponse(notification),
                        cancellationToken);

                notification.MarkDelivered();
            }

            return pending.Count;
        }, cancellationToken);

        if (result.IsError)
            throw new JobExecutionException(result.FirstError.Description);
    }
}
