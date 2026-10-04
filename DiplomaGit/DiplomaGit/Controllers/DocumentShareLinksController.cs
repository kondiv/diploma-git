using DiplomaGit.Application.Contracts.Documents.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/document-share-links")]
[Produces("application/json")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
public sealed class DocumentShareLinksController : ControllerBase
{
    /// <summary>Присоединяет текущего пользователя к документу по ссылке.</summary>
    [HttpGet("{token}/claim")]
    [ProducesResponseType(typeof(DocumentShareLinkClaimResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<DocumentShareLinkClaimResponse> Claim(string token) =>
        throw new NotImplementedException();
}
