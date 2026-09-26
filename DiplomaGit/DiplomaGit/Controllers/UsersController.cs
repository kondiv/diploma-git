using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Contracts.Users.Requests;
using DiplomaGit.Application.Contracts.Users.Responses;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Mappings;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Application.Users.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/users")]
[Produces("application/json")]
public sealed class UsersController(
    IUserService userService,
    IGroupService groupService) : ControllerBase
{
    /// <summary>Возвращает профиль текущего пользователя, создавая локальный профиль при первом запросе.</summary>
    [HttpGet("me")]
    [ProducesResponseType(typeof(CurrentUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserResponse>> GetCurrentUser(
        CancellationToken cancellationToken)
    {
        var result = await userService.GetCurrentAsync(cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(ToResponse(result.Value));
    }

    /// <summary>Изменяет отображаемое имя текущего пользователя.</summary>
    [HttpPatch("me")]
    [ProducesResponseType(typeof(CurrentUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CurrentUserResponse>> UpdateCurrentUser(
        [FromBody] UpdateCurrentUserRequest request,
        CancellationToken cancellationToken)
    {
        var result = await userService.ChangeDisplayNameAsync(
            request.DisplayName,
            cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(ToResponse(result.Value));
    }

    /// <summary>Загружает или заменяет аватар текущего пользователя.</summary>
    [HttpPut("me/avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UserService.MaxAvatarSizeBytes + 64 * 1024)]
    [ProducesResponseType(typeof(CurrentUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CurrentUserResponse>> UploadAvatar(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        await using var content = new MemoryStream();
        await file.CopyToAsync(content, cancellationToken);

        var result = await userService.UploadAvatarAsync(
            content.ToArray(),
            file.ContentType,
            cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(ToResponse(result.Value));
    }

    /// <summary>Удаляет аватар текущего пользователя.</summary>
    [HttpDelete("me/avatar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> DeleteAvatar(CancellationToken cancellationToken)
    {
        var result = await userService.DeleteAvatarAsync(cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : NoContent();
    }

    /// <summary>Возвращает публичную часть профиля пользователя.</summary>
    [HttpGet("{userId:guid}")]
    [ProducesResponseType(typeof(PublicUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicUserResponse>> GetUser(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var result = await userService.GetByIdAsync(userId, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(ToResponse(result.Value));
    }

    /// <summary>Возвращает содержимое аватара пользователя.</summary>
    [HttpGet("{userId:guid}/avatar")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> GetAvatar(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var result = await userService.GetAvatarAsync(userId, cancellationToken);
        if (result.IsError)
            return this.Problem(result.Errors);

        Response.Headers.CacheControl = Request.Query.ContainsKey("v")
            ? "public,max-age=31536000,immutable"
            : "public,max-age=3600";
        if (!string.IsNullOrWhiteSpace(result.Value.EntityTag))
            Response.Headers.ETag = result.Value.EntityTag;

        return File(result.Value.Content, result.Value.ContentType);
    }

    /// <summary>Возвращает группы текущего пользователя. Чужой userId возвращает 403.</summary>
    [HttpGet("{userId:guid}/groups")]
    [ProducesResponseType(typeof(IReadOnlyCollection<UserGroupMembershipResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyCollection<UserGroupMembershipResponse>>> GetUserGroups(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var result = await groupService.ListUserGroupsAsync(userId, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    private CurrentUserResponse ToResponse(UserProfile profile) =>
        UserMapper.ToCurrentResponse(
            profile,
            GetAvatarUrl(profile.Id, profile.AvatarVersion));

    private PublicUserResponse ToResponse(PublicUserProfile profile) =>
        UserMapper.ToPublicResponse(
            profile,
            GetAvatarUrl(profile.Id, profile.AvatarVersion));

    private string? GetAvatarUrl(Guid userId, string? avatarVersion) =>
        avatarVersion is null
            ? null
            : Url.Action(nameof(GetAvatar), values: new { userId, v = avatarVersion })
                ?? $"/api/v1/users/{userId:D}/avatar?v={avatarVersion}";
}
