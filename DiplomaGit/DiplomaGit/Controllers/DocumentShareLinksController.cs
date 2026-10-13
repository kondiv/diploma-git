using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Produces("application/json")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[Route("api/v1/document-share-links")]
public sealed class DocumentShareLinksController(IDocumentService documentService) : ControllerBase
{
    /// <summary>Присоединяет текущего пользователя к документу по одноразовой ссылке.</summary>
    [HttpGet("{token}/claim")]
    [ProducesResponseType(typeof(DocumentShareLinkClaimResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentShareLinkClaimResponse>> Claim(
        string token,
        CancellationToken cancellationToken)
    {
        var result = await documentService.ClaimShareLinkAsync(token, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }
}
