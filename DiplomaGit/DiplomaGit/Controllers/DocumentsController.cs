using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/documents")]
[Produces("application/json")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
public sealed class DocumentsController : ControllerBase
{
    /// <summary>Возвращает документы, созданные текущим пользователем.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyCollection<DocumentListItemResponse>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyCollection<DocumentListItemResponse>> GetCreatedDocuments() =>
        throw new NotImplementedException();

    /// <summary>Создаёт личный документ.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(DocumentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<DocumentResponse> CreateDocument([FromBody] CreateDocumentRequest request) =>
        throw new NotImplementedException();

    /// <summary>Возвращает документ вместе с его содержимым.</summary>
    [HttpGet("{documentId:guid}")]
    [ProducesResponseType(typeof(DocumentDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<DocumentDetailsResponse> GetDocument(Guid documentId) =>
        throw new NotImplementedException();

    /// <summary>Скачивает документ в формате DOCX.</summary>
    [HttpGet("{documentId:guid}/file")]
    [Produces("application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult DownloadDocument(Guid documentId) =>
        throw new NotImplementedException();

    /// <summary>Обновляет название, стиль и содержимое документа.</summary>
    [HttpPut("{documentId:guid}")]
    [ProducesResponseType(typeof(UpdateDocumentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<UpdateDocumentResponse> UpdateDocument(
        Guid documentId,
        [FromBody] UpdateDocumentRequest request) =>
        throw new NotImplementedException();

    /// <summary>Удаляет личный документ.</summary>
    [HttpDelete("{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult DeleteDocument(Guid documentId) =>
        throw new NotImplementedException();

    /// <summary>Возвращает пользователей, имеющих доступ к документу.</summary>
    [HttpGet("{documentId:guid}/users")]
    [ProducesResponseType(typeof(IReadOnlyCollection<DocumentUserAccessResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<IReadOnlyCollection<DocumentUserAccessResponse>> GetDocumentUsers(Guid documentId) =>
        throw new NotImplementedException();

    /// <summary>Создаёт ссылку для предоставления доступа к документу.</summary>
    [HttpPost("{documentId:guid}/share-links")]
    [ProducesResponseType(typeof(DocumentShareLinkResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public ActionResult<DocumentShareLinkResponse> CreateShareLink(
        Guid documentId,
        [FromBody] CreateDocumentShareLinkRequest request) =>
        throw new NotImplementedException();
}
