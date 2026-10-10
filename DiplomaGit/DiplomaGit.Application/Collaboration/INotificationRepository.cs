using DiplomaGit.Application.Contracts.Notifications.Responses;
using DiplomaGit.Domain.Notifications;

namespace DiplomaGit.Application.Collaboration;

public interface INotificationRepository
{
    Task<Notification?> GetNotificationAsync(Guid userId, string type, Guid referenceId, CancellationToken cancellationToken);

    Task<Notification?> GetNotificationAsync(Guid userId, Guid id, CancellationToken cancellationToken);

    Task<NotificationListResponse> ListNotificationsAsync(Guid userId, int page, int pageSize, CancellationToken cancellationToken);

    Task<IReadOnlyCollection<Notification>> ListPendingDeliveryAsync(int batchSize, CancellationToken cancellationToken);

    void Add(Notification notification);
}
