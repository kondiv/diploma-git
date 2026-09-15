using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Application.Contracts.Groups.Responses;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Route("api/v1/groups")]
[Produces("application/json")]
public sealed class GroupsController : ControllerBase
{
    /// <summary>Создаёт группу. Инициатор становится её администратором и участником с ролью Member.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public ActionResult<GroupResponse> CreateGroup([FromBody] CreateGroupRequest request) =>
        throw new NotImplementedException();

    /// <summary>Возвращает постраничный список групп с опциональным поиском по названию.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(GroupListResponse), StatusCodes.Status200OK)]
    public ActionResult<GroupListResponse> GetGroups([AsParameters] GetGroupsRequest request) =>
        throw new NotImplementedException();

    /// <summary>Возвращает группу целиком, включая состав участников.</summary>
    [HttpGet("{groupId:guid}")]
    [ProducesResponseType(typeof(GroupDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<GroupDetailsResponse> GetGroupById(Guid groupId) =>
        throw new NotImplementedException();

    /// <summary>Переименовывает группу.</summary>
    [HttpPatch("{groupId:guid}")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<GroupResponse> RenameGroup(Guid groupId, [FromBody] RenameGroupRequest request) =>
        throw new NotImplementedException();

    /// <summary>Начинает возобновляемое удаление группы после точного подтверждения её названия.</summary>
    [HttpDelete("{groupId:guid}")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<GroupResponse> DeleteGroup(Guid groupId, [FromBody] DeleteGroupRequest request) =>
        throw new NotImplementedException();

    /// <summary>Изменяет общую настройку чтения чужих документов обычными участниками.</summary>
    [HttpPatch("{groupId:guid}/settings/member-document-visibility")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<GroupResponse> UpdateMemberDocumentVisibility(
        Guid groupId,
        [FromBody] UpdateMemberDocumentVisibilityRequest request) =>
        throw new NotImplementedException();

    /// <summary>Создаёт ожидающую передачу администрирования другому участнику.</summary>
    [HttpPost("{groupId:guid}/administration-transfer")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<GroupResponse> RequestAdministrationTransfer(
        Guid groupId,
        [FromBody] TransferGroupAdministrationRequest request) =>
        throw new NotImplementedException();

    /// <summary>Принимает ожидающую передачу администрирования.</summary>
    [HttpPost("{groupId:guid}/administration-transfer/accept")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<GroupResponse> AcceptAdministrationTransfer(Guid groupId) =>
        throw new NotImplementedException();

    /// <summary>Отклоняет ожидающую передачу администрирования.</summary>
    [HttpPost("{groupId:guid}/administration-transfer/reject")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<GroupResponse> RejectAdministrationTransfer(Guid groupId) =>
        throw new NotImplementedException();

    /// <summary>Отменяет ожидающую передачу администрирования.</summary>
    [HttpDelete("{groupId:guid}/administration-transfer")]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<GroupResponse> CancelAdministrationTransfer(Guid groupId) =>
        throw new NotImplementedException();

    /// <summary>Возвращает участников группы с их ролями.</summary>
    [HttpGet("{groupId:guid}/members")]
    [ProducesResponseType(typeof(IReadOnlyCollection<GroupMemberSummary>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<IReadOnlyCollection<GroupMemberSummary>> GetGroupMembers(Guid groupId) =>
        throw new NotImplementedException();

    /// <summary>Добавляет участника в группу с ролью Member.</summary>
    [HttpPost("{groupId:guid}/members")]
    [ProducesResponseType(typeof(GroupMembershipResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<GroupMembershipResponse> AddGroupMember(
        Guid groupId,
        [FromBody] AddGroupMemberRequest request) =>
        throw new NotImplementedException();

    /// <summary>Возвращает членство конкретного пользователя в группе, если он в ней состоит.</summary>
    [HttpGet("{groupId:guid}/members/{userId:guid}")]
    [ProducesResponseType(typeof(GroupMembershipResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<GroupMembershipResponse> GetGroupMember(Guid groupId, Guid userId) =>
        throw new NotImplementedException();

    /// <summary>Изменяет роль участника. Инициатор берётся из токена.</summary>
    [HttpPatch("{groupId:guid}/members/{userId:guid}")]
    [ProducesResponseType(typeof(GroupMembershipResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<GroupMembershipResponse> ChangeGroupMemberRole(
        Guid groupId,
        Guid userId,
        [FromBody] ChangeGroupMemberRoleRequest request) =>
        throw new NotImplementedException();

    /// <summary>Исключает участника из группы или позволяет ему выйти самостоятельно.</summary>
    [HttpDelete("{groupId:guid}/members/{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult RemoveGroupMember(Guid groupId, Guid userId) =>
        throw new NotImplementedException();
}
