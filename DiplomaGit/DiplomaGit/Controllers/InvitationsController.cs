using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Contracts.Invitations.Requests;
using DiplomaGit.Application.Contracts.Invitations.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
[Produces("application/json")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public sealed class InvitationsController(IInvitationService invitationService) : ControllerBase
{
    /// <summary>Возвращает конкретное приглашение только его подтверждённому адресату. Не выполняет вступление.</summary>
    [HttpGet("invitations/{id:guid}")]
    [ProducesResponseType(typeof(InvitationResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<InvitationResponse>> Get(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await invitationService.GetAsync(id, cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Создаёт приглашение по email или повторно отправляет ожидающее приглашение с новым сроком.</summary>
    [HttpPost("groups/{groupId:guid}/invitations")]
    [ProducesResponseType(typeof(InvitationResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<InvitationResponse>> Send(
        Guid groupId,
        [FromBody] SendInvitationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await invitationService.SendAsync(groupId, request, cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Повторно отправляет существующее приглашение, отсчитывая срок заново от текущего времени.</summary>
    [HttpPost("groups/{groupId:guid}/invitations/{id:guid}/resend")]
    [ProducesResponseType(typeof(InvitationResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<InvitationResponse>> Resend(
        Guid groupId,
        Guid id,
        [FromBody] ResendInvitationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await invitationService.ResendAsync(groupId, id, request, cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Отменяет активное приглашение. Доступно текущему администратору или Manager группы.</summary>
    [HttpPost("groups/{groupId:guid}/invitations/{id:guid}/cancel")]
    [ProducesResponseType(typeof(InvitationResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<InvitationResponse>> Cancel(
        Guid groupId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await invitationService.CancelAsync(groupId, id, cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Возвращает страницу приглашений группы для текущего администратора или Manager.</summary>
    [HttpGet("groups/{groupId:guid}/invitations")]
    [ProducesResponseType(typeof(IReadOnlyCollection<InvitationResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<InvitationResponse>>> ListGroup(
        Guid groupId,
        [FromQuery] GetGroupInvitationsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await invitationService.ListGroupAsync(groupId, request, cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Возвращает входящие приглашения текущего пользователя с подтверждённым email.</summary>
    [HttpGet("invitations")]
    [ProducesResponseType(typeof(IReadOnlyCollection<InvitationResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<InvitationResponse>>> Incoming(
        CancellationToken cancellationToken)
    {
        var result = await invitationService.ListIncomingAsync(cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Принимает активное приглашение и добавляет его адресата в группу с ролью Member.</summary>
    [HttpPost("invitations/{id:guid}/accept")]
    [ProducesResponseType(typeof(InvitationResponse), StatusCodes.Status200OK)]
    public Task<ActionResult<InvitationResponse>> Accept(
        Guid id,
        CancellationToken cancellationToken) =>
        Respond(id, accept: true, cancellationToken);

    /// <summary>Отклоняет активное приглашение от имени его подтверждённого адресата.</summary>
    [HttpPost("invitations/{id:guid}/reject")]
    [ProducesResponseType(typeof(InvitationResponse), StatusCodes.Status200OK)]
    public Task<ActionResult<InvitationResponse>> Reject(
        Guid id,
        CancellationToken cancellationToken) =>
        Respond(id, accept: false, cancellationToken);

    private async Task<ActionResult<InvitationResponse>> Respond(
        Guid id,
        bool accept,
        CancellationToken cancellationToken)
    {
        var result = await invitationService.RespondAsync(id, accept, cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }
}
