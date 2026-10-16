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
[Route("api/v1/groups/{groupId:guid}/documents")]
public sealed class GroupDocumentsController(IDocumentService documentService) : ControllerBase
{
    /// <summary>Возвращает доступные текущему участнику документы выбранной группы.</summary>
    [HttpGet]
    [ProducesResponseType(
        typeof(IReadOnlyCollection<DocumentListItemResponse>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyCollection<DocumentListItemResponse>>> GetGroupDocuments(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var result = await documentService.ListForGroupAsync(groupId, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : Ok(result.Value);
    }

    /// <summary>Удаляет документ группы с учётом роли и авторства.</summary>
    [HttpDelete("{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> DeleteGroupDocument(
        Guid groupId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var result = await documentService.DeleteForGroupAsync(
            groupId,
            documentId,
            cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : NoContent();
    }

    /// <summary>Создаёт документ в выбранной группе, если текущий пользователь состоит в ней.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(DocumentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentResponse>> CreateGroupDocument(
        Guid groupId,
        [FromBody] CreateDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await documentService.CreateForGroupAsync(
            groupId,
            request,
            cancellationToken);

        if (result.IsError)
            return this.Problem(result.Errors);

        return CreatedAtAction(
            nameof(DocumentsController.GetDocument),
            "Documents",
            new { documentId = result.Value.Id },
            result.Value);
    }
}
