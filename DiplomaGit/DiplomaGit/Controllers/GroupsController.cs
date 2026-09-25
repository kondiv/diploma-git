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
public sealed class GroupsController(GroupService groups) : ControllerBase
{
    /// <summary>Создаёт группу. Инициатор становится её администратором и участником с ролью Member.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateGroup([FromBody] CreateGroupRequest request, CancellationToken cancellationToken)
    {
        var result = await groups.CreateAsync(request.Name, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : CreatedAtAction(nameof(GetGroupById), new { groupId = result.Value.Id }, result.Value);
    }

    /// <summary>Возвращает только группы текущего пользователя с пагинацией и поиском по названию.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(GroupListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetGroups([FromQuery] GetGroupsRequest request, CancellationToken cancellationToken)
    {
        var result = await groups.ListAsync(request.Search, request.Page, request.PageSize, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Возвращает группу целиком, включая состав участников.</summary>
    [HttpGet("{groupId:guid}")]
    [ProducesResponseType(typeof(GroupDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetGroupById(Guid groupId, CancellationToken cancellationToken)
    {
        var result = await groups.GetAsync(groupId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Переименовывает группу.</summary>
    [HttpPatch("{groupId:guid}")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RenameGroup(Guid groupId, [FromBody] RenameGroupRequest request, CancellationToken cancellationToken)
    {
        var result = await groups.RenameAsync(groupId, request.Name, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Начинает возобновляемое удаление группы после точного подтверждения её названия.</summary>
    [HttpDelete("{groupId:guid}")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteGroup(Guid groupId, [FromBody] DeleteGroupRequest request, CancellationToken cancellationToken)
    {
        var result = await groups.DeleteAsync(groupId, request.ConfirmationName, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : AcceptedAtAction(nameof(GetGroupById), new { groupId }, result.Value);
    }

    /// <summary>Изменяет общую настройку чтения чужих документов обычными участниками.</summary>
    [HttpPatch("{groupId:guid}/settings/member-document-visibility")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateMemberDocumentVisibility(
        Guid groupId,
        [FromBody] UpdateMemberDocumentVisibilityRequest request, CancellationToken cancellationToken)
    {
        var result = await groups.SetVisibilityAsync(groupId, request.MembersCanViewDocuments, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Создаёт ожидающую передачу администрирования другому участнику.</summary>
    [HttpPost("{groupId:guid}/administration-transfer")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RequestAdministrationTransfer(
        Guid groupId,
        [FromBody] TransferGroupAdministrationRequest request, CancellationToken cancellationToken)
    {
        var result = await groups.RequestTransferAsync(groupId, request.TargetUserId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Принимает ожидающую передачу администрирования.</summary>
    [HttpPost("{groupId:guid}/administration-transfer/accept")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AcceptAdministrationTransfer(Guid groupId, CancellationToken cancellationToken)
    {
        var result = await groups.AcceptTransferAsync(groupId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Отклоняет ожидающую передачу администрирования.</summary>
    [HttpPost("{groupId:guid}/administration-transfer/reject")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RejectAdministrationTransfer(Guid groupId, CancellationToken cancellationToken)
    {
        var result = await groups.RejectTransferAsync(groupId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Отменяет ожидающую передачу администрирования.</summary>
    [HttpDelete("{groupId:guid}/administration-transfer")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelAdministrationTransfer(Guid groupId, CancellationToken cancellationToken)
    {
        var result = await groups.CancelTransferAsync(groupId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Возвращает участников группы с их ролями.</summary>
    [HttpGet("{groupId:guid}/members")]
    [ProducesResponseType(typeof(IReadOnlyCollection<GroupMemberSummary>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetGroupMembers(Guid groupId, CancellationToken cancellationToken)
    {
        var result = await groups.GetAsync(groupId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value.Members);
    }

    /// <summary>Добавляет участника в группу с ролью Member.</summary>
    [HttpPost("{groupId:guid}/members")]
    [ProducesResponseType(typeof(GroupMembershipResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddGroupMember(
        Guid groupId,
        [FromBody] AddGroupMemberRequest request, CancellationToken cancellationToken)
    {
        var result = await groups.AddMemberAsync(groupId, request.UserId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : CreatedAtAction(nameof(GetGroupMember), new { groupId, userId = result.Value.UserId }, result.Value);
    }

    /// <summary>Возвращает членство конкретного пользователя в группе, если он в ней состоит.</summary>
    [HttpGet("{groupId:guid}/members/{userId:guid}")]
    [ProducesResponseType(typeof(GroupMembershipResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetGroupMember(Guid groupId, Guid userId, CancellationToken cancellationToken)
    {
        var result = await groups.GetMemberAsync(groupId, userId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Изменяет роль участника. Инициатор берётся из токена.</summary>
    [HttpPatch("{groupId:guid}/members/{userId:guid}")]
    [ProducesResponseType(typeof(GroupMembershipResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeGroupMemberRole(
        Guid groupId,
        Guid userId,
        [FromBody] ChangeGroupMemberRoleRequest request, CancellationToken cancellationToken)
    {
        var result = await groups.ChangeRoleAsync(groupId, userId, request.Role, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Исключает участника из группы или позволяет ему выйти самостоятельно.</summary>
    [HttpDelete("{groupId:guid}/members/{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RemoveGroupMember(Guid groupId, Guid userId, CancellationToken cancellationToken)
    {
        var result = await groups.RemoveMemberAsync(groupId, userId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : NoContent();
    }
}
