using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Contracts.Notifications.Responses;
using DiplomaGit.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace DiplomaGit.Infrastructure.Persistence.Repositories;

public sealed class NotificationRepository(AppDbContext dbContext) : INotificationRepository
{
    public Task<Notification?> GetNotificationAsync(
        Guid userId,
        string type,
        Guid referenceId,
        CancellationToken cancellationToken) =>
        dbContext.Notifications.SingleOrDefaultAsync(
            notification => notification.UserId == userId
                && notification.Type == type
                && notification.ReferenceId == referenceId,
            cancellationToken);

    public Task<Notification?> GetNotificationAsync(
        Guid userId,
        Guid id,
        CancellationToken cancellationToken) =>
        dbContext.Notifications.SingleOrDefaultAsync(
            notification => notification.UserId == userId && notification.Id == id,
            cancellationToken);

    public async Task<NotificationListResponse> ListNotificationsAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Notifications.Where(notification => notification.UserId == userId);
        var totalCount = await query.CountAsync(cancellationToken);
        var unreadCount = await query.CountAsync(notification => notification.ReadAtUtc == null, cancellationToken);
        var notifications = await query
            .OrderByDescending(notification => notification.CreatedAtUtc)
            .ThenBy(notification => notification.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToArrayAsync(cancellationToken);

        return new NotificationListResponse(
            notifications.Select(CollaborationMapper.ToNotificationResponse).ToArray(),
            page,
            pageSize,
            totalCount,
            unreadCount);
    }

    public async Task<IReadOnlyCollection<Notification>> ListPendingDeliveryAsync(
        int batchSize,
        CancellationToken cancellationToken) =>
        await dbContext.Notifications
            .Where(notification => notification.PendingDelivery)
            .OrderBy(notification => notification.UpdatedAtUtc)
            .ThenBy(notification => notification.Id)
            .Take(batchSize)
            .ToArrayAsync(cancellationToken);

    public void Add(Notification notification) => dbContext.Notifications.Add(notification);
}
