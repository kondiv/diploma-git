namespace DiplomaGit.Application.Contracts.Notifications.Responses;

public sealed record NotificationResponse(
    Guid Id,
    string Type,
    Guid ReferenceId,
    string Title,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    DateTime? ReadAtUtc);
