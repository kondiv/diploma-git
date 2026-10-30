// Возвращает серверную карту страниц; запрос черновика не сохраняет документ и не меняет его стиль.
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/documents/{documentId:guid}/layout")]
public sealed class DocumentLayoutController(IDocumentService documents) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(DocumentLayout), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentLayout>> Get(Guid documentId, CancellationToken cancellationToken)
    {
        var result = await documents.CalculateLayoutAsync(documentId, null, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpPost]
    [ProducesResponseType(typeof(DocumentLayout), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentLayout>> Calculate(
        Guid documentId,
        CalculateDocumentLayoutRequest request,
        CancellationToken cancellationToken)
    {
        var result = await documents.CalculateLayoutAsync(documentId, request.Content, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }
}
