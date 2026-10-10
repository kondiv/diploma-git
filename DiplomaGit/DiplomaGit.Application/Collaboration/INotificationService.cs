using ErrorOr;
using DiplomaGit.Application.Contracts.Notifications.Requests;
using DiplomaGit.Application.Contracts.Notifications.Responses;

namespace DiplomaGit.Application.Collaboration;

public interface INotificationService
{
    Task<ErrorOr<NotificationListResponse>> ListAsync(GetNotificationsRequest request, CancellationToken cancellationToken = default);
    Task<ErrorOr<NotificationResponse>> MarkReadAsync(Guid id, CancellationToken cancellationToken = default);
}
