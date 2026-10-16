namespace DiplomaGit.Application.Contracts.Notifications.Responses;

public sealed record NotificationListResponse(
    IReadOnlyCollection<NotificationResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int UnreadCount);
