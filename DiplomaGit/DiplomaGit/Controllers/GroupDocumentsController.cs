using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/groups/{groupId:guid}/documents")]
[Produces("application/json")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
public sealed class GroupDocumentsController : ControllerBase
{
    /// <summary>Возвращает документы выбранной группы.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyCollection<DocumentListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<IReadOnlyCollection<DocumentListItemResponse>> GetGroupDocuments(Guid groupId) =>
        throw new NotImplementedException();

    /// <summary>Создаёт документ в выбранной группе.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(DocumentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<DocumentResponse> CreateGroupDocument(
        Guid groupId,
        [FromBody] CreateDocumentRequest request) =>
        throw new NotImplementedException();

    /// <summary>Удаляет конкретный документ из группы.</summary>
    [HttpDelete("{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult DeleteGroupDocument(Guid groupId, Guid documentId) =>
        throw new NotImplementedException();
}
