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
[Route("api/v1/document-styles")]
public sealed class DocumentStylesController(IDocumentStyleService styles) : ControllerBase
{
    [HttpDelete("{styleId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete(Guid styleId, CancellationToken cancellationToken)
    {
        var result = await styles.DeleteAsync(styleId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : NoContent();
    }
    /// <summary>Возвращает системные и доступные пользователю стили.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyCollection<DocumentStyleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyCollection<DocumentStyleResponse>>> List(
        [FromQuery] Guid? groupId,
        CancellationToken cancellationToken)
    {
        var result = await styles.ListAsync(groupId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Создаёт личный стиль с типизированными параметрами страницы и абзацев.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(DocumentStyleResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DocumentStyleResponse>> Create(
        [FromBody] CreateDocumentStyleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await styles.CreatePersonalAsync(request, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : CreatedAtAction(nameof(List), new { }, result.Value);
    }

    /// <summary>Изменяет собственный личный или управляемый групповой стиль.</summary>
    [HttpPut("{styleId:guid}")]
    [ProducesResponseType(typeof(DocumentStyleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentStyleResponse>> Update(
        Guid styleId,
        [FromBody] UpdateDocumentStyleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await styles.UpdateAsync(styleId, request, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }
}
