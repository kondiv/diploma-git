using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Produces("application/json")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[Route("api/v1/groups/{groupId:guid}/document-styles")]
public sealed class GroupDocumentStylesController(IDocumentStyleService styles) : ControllerBase
{
    /// <summary>Создаёт стиль группы. Доступно администратору и Manager.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(DocumentStyleResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentStyleResponse>> Create(
        Guid groupId,
        [FromBody] CreateDocumentStyleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await styles.CreateForGroupAsync(groupId, request, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Created($"/api/v1/document-styles/{result.Value.Id}", result.Value);
    }
}
