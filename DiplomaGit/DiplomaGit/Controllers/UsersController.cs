using DiplomaGit.Application.Contracts.Users.Responses;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Route("api/v1/users")]
[Produces("application/json")]
public sealed class UsersController : ControllerBase
{
    /// <summary>Возвращает все группы, в которых состоит пользователь, вместе с его ролью в каждой.</summary>
    [HttpGet("{userId:guid}/groups")]
    [ProducesResponseType(typeof(IReadOnlyCollection<UserGroupMembershipResponse>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyCollection<UserGroupMembershipResponse>> GetUserGroups(Guid userId) =>
        throw new NotImplementedException();
}
