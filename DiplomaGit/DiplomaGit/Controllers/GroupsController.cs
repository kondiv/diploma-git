using DiplomaGit.Application.Groups;
using Microsoft.AspNetCore.Authorization;
using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Application.Contracts.Groups.Responses;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[Route("api/v1/groups")]
[Produces("application/json")]
public sealed class GroupsController(IGroupService groupService) : ControllerBase
{
    /// <summary>Создаёт группу. Инициатор становится её администратором и участником с ролью Member.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GroupResponse>> CreateGroup(
        [FromBody] CreateGroupRequest request,
        CancellationToken cancellationToken)
    {
        var result = await groupService.CreateAsync(request, cancellationToken);
        if (result.IsError)
            return this.Problem(result.Errors);

        return CreatedAtAction(
            nameof(GetGroupById),
            new { groupId = result.Value.Id },
            result.Value);
    }

    /// <summary>Возвращает только группы текущего пользователя с пагинацией и поиском по названию.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(GroupListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GroupListResponse>> GetGroups(
        [FromQuery] GetGroupsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await groupService.ListAsync(request, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Возвращает группу целиком, включая состав участников.</summary>
    [HttpGet("{groupId:guid}")]
    [ProducesResponseType(typeof(GroupDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GroupDetailsResponse>> GetGroupById(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var result = await groupService.GetAsync(groupId, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Переименовывает группу.</summary>
    [HttpPatch("{groupId:guid}")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GroupResponse>> RenameGroup(
        Guid groupId,
        [FromBody] RenameGroupRequest request,
        CancellationToken cancellationToken)
    {
        var result = await groupService.RenameAsync(groupId, request, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Удаляет группу после точного подтверждения её названия.</summary>
    [HttpDelete("{groupId:guid}")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GroupResponse>> DeleteGroup(
        Guid groupId,
        [FromBody] DeleteGroupRequest request,
        CancellationToken cancellationToken)
    {
        var result = await groupService.DeleteAsync(groupId, request, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Изменяет общую настройку чтения чужих документов обычными участниками.</summary>
    [HttpPatch("{groupId:guid}/settings/member-document-visibility")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GroupResponse>> UpdateMemberDocumentVisibility(
        Guid groupId,
        [FromBody] UpdateMemberDocumentVisibilityRequest request,
        CancellationToken cancellationToken)
    {
        var result = await groupService.SetVisibilityAsync(groupId, request, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Создаёт ожидающую передачу администрирования другому участнику.</summary>
    [HttpPost("{groupId:guid}/administration-transfer")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GroupResponse>> RequestAdministrationTransfer(
        Guid groupId,
        [FromBody] TransferGroupAdministrationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await groupService.RequestAdministrationTransferAsync(
            groupId,
            request,
            cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Принимает ожидающую передачу администрирования.</summary>
    [HttpPost("{groupId:guid}/administration-transfer/accept")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GroupResponse>> AcceptAdministrationTransfer(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var result = await groupService.AcceptAdministrationTransferAsync(
            groupId,
            cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Отклоняет ожидающую передачу администрирования.</summary>
    [HttpPost("{groupId:guid}/administration-transfer/reject")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GroupResponse>> RejectAdministrationTransfer(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var result = await groupService.RejectAdministrationTransferAsync(
            groupId,
            cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Отменяет ожидающую передачу администрирования.</summary>
    [HttpDelete("{groupId:guid}/administration-transfer")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GroupResponse>> CancelAdministrationTransfer(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var result = await groupService.CancelAdministrationTransferAsync(
            groupId,
            cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Возвращает участников группы с их ролями.</summary>
    [HttpGet("{groupId:guid}/members")]
    [ProducesResponseType(typeof(IReadOnlyCollection<GroupMemberSummary>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyCollection<GroupMemberSummary>>> GetGroupMembers(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var result = await groupService.GetAsync(groupId, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value.Members);
    }

    /// <summary>Добавляет участника в группу с ролью Member.</summary>
    [HttpPost("{groupId:guid}/members")]
    [ProducesResponseType(typeof(GroupMembershipResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GroupMembershipResponse>> AddGroupMember(
        Guid groupId,
        [FromBody] AddGroupMemberRequest request,
        CancellationToken cancellationToken)
    {
        var result = await groupService.AddMemberAsync(groupId, request, cancellationToken);
        if (result.IsError)
            return this.Problem(result.Errors);

        return CreatedAtAction(
            nameof(GetGroupMember),
            new { groupId, userId = result.Value.UserId },
            result.Value);
    }

    /// <summary>Возвращает членство конкретного пользователя в группе, если он в ней состоит.</summary>
    [HttpGet("{groupId:guid}/members/{userId:guid}")]
    [ProducesResponseType(typeof(GroupMembershipResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GroupMembershipResponse>> GetGroupMember(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var result = await groupService.GetMemberAsync(groupId, userId, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Изменяет роль участника. Инициатор берётся из токена.</summary>
    [HttpPatch("{groupId:guid}/members/{userId:guid}")]
    [ProducesResponseType(typeof(GroupMembershipResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GroupMembershipResponse>> ChangeGroupMemberRole(
        Guid groupId,
        Guid userId,
        [FromBody] ChangeGroupMemberRoleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await groupService.ChangeRoleAsync(groupId, userId, request, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Исключает участника из группы или позволяет ему выйти самостоятельно.</summary>
    [HttpDelete("{groupId:guid}/members/{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RemoveGroupMember(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var result = await groupService.RemoveMemberAsync(groupId, userId, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : NoContent();
    }
}
