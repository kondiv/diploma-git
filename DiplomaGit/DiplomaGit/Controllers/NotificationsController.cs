using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Contracts.Notifications.Requests;
using DiplomaGit.Application.Contracts.Notifications.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/notifications")]
[Produces("application/json")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public sealed class NotificationsController(INotificationService notificationService) : ControllerBase
{
    /// <summary>Возвращает страницу личного журнала уведомлений и количество непрочитанных записей.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(NotificationListResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationListResponse>> List(
        [FromQuery] GetNotificationsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await notificationService.ListAsync(request, cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Помечает своё уведомление прочитанным. Повторное прочтение не изменяет дату.</summary>
    [HttpPost("{id:guid}/read")]
    [ProducesResponseType(typeof(NotificationResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationResponse>> Read(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await notificationService.MarkReadAsync(id, cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }
}
