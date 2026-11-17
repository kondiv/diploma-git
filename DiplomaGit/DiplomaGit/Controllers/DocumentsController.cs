// Принимает HTTP-запросы документов, включая загрузку и скачивание DOCX.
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
[Route("api/v1/documents")]
public sealed class DocumentsController(IDocumentService documentService) : ControllerBase
{
    /// <summary>Загружает личный DOCX, создавая стиль из файла или применяя выбранный стиль.</summary>
    /// <remarks>Для стороннего DOCX исходные колонтитулы, схемы нумерации и сложные объекты сохраняются.</remarks>
    /// <param name="file">Документ в формате DOCX.</param>
    /// <param name="styleId">Идентификатор доступного личного или системного стиля. Если не указан, создаётся новый стиль из файла.</param>
    /// <param name="cancellationToken">Отмена запроса.</param>
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [DisableRequestSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = long.MaxValue)]
    [ProducesResponseType(typeof(DocumentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<DocumentResponse>> ImportDocument(
        IFormFile file,
        [FromForm] Guid? styleId = null,
        [FromForm] string? title = null,
        [FromForm] string? styleName = null,
        CancellationToken cancellationToken = default)
    {
        if (Request.Form.ContainsKey("groupId") || Request.Query.ContainsKey("groupId"))
        {
            return this.Problem([DocumentErrors.ImportPersonalOnly]);
        }

        if (file.Length == 0)
        {
            return this.Problem([DocumentErrors.InvalidImport]);
        }

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);
        var result = await documentService.ImportPersonalAsync(
            file.FileName,
            buffer.ToArray(),
            styleId,
            title, styleName, cancellationToken);
        return result.IsError ? this.Problem(result.Errors)
            : CreatedAtAction(nameof(GetDocument), new
            {
                documentId = result.Value.Id
            }, result.Value);
    }

    [HttpPost("migrate-draft")]
    [ProducesResponseType(typeof(DocumentResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<DocumentResponse>> MigrateDraft(MigrateDocumentDraftRequest request, CancellationToken cancellationToken)
    {
        var result = await documentService.MigrateDraftAsync(request, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : CreatedAtAction(nameof(GetDocument), new { documentId = result.Value.Id }, result.Value);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyCollection<DocumentListItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<DocumentListItemResponse>>> GetCreatedDocuments(
        CancellationToken cancellationToken)
    {
        var result = await documentService.ListCreatedAsync(cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpPost]
    [ProducesResponseType(typeof(DocumentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentResponse>> CreateDocument(
        [FromBody] CreateDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await documentService.CreateAsync(request, cancellationToken);
        if (result.IsError)
            return this.Problem(result.Errors);

        return CreatedAtAction(
            nameof(GetDocument),
            new
            {
                documentId = result.Value.Id
            },
            result.Value);
    }

    [HttpGet("{documentId:guid}")]
    [ProducesResponseType(typeof(DocumentDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentDetailsResponse>> GetDocument(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var result = await documentService.GetAsync(documentId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpGet("{documentId:guid}/file")]
    [Produces("application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DownloadDocument(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var result = await documentService.DownloadAsync(documentId, cancellationToken);
        return result.IsError
            ? this.Problem(result.Errors)
            : File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HttpPut("{documentId:guid}")]
    [ProducesResponseType(typeof(UpdateDocumentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UpdateDocumentResponse>> UpdateDocument(
        Guid documentId,
        [FromBody] UpdateDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await documentService.UpdateAsync(documentId, request, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Назначает документу готовый или пользовательский стиль и применяет его к содержимому.</summary>
    [HttpPut("{documentId:guid}/style")]
    [ProducesResponseType(typeof(DocumentDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentDetailsResponse>> ApplyStyle(
        Guid documentId,
        [FromBody] ApplyDocumentStyleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await documentService.ApplyStyleAsync(
            documentId,
            request,
            cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpDelete("{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> DeleteDocument(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var result = await documentService.DeleteAsync(documentId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : NoContent();
    }

    [HttpGet("{documentId:guid}/users")]
    [ProducesResponseType(typeof(IReadOnlyCollection<DocumentUserAccessResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyCollection<DocumentUserAccessResponse>>> GetDocumentUsers(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var result = await documentService.ListDocumentUsersAsync(documentId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpPost("{documentId:guid}/share-links")]
    [ProducesResponseType(typeof(DocumentShareLinkResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentShareLinkResponse>> CreateShareLink(
        Guid documentId,
        [FromBody] CreateDocumentShareLinkRequest request,
        CancellationToken cancellationToken)
    {
        var result = await documentService.CreateShareLinkAsync(
            documentId,
            request,
            cancellationToken);

        if (result.IsError)
            return this.Problem(result.Errors);

        var claimLink = $"{Request.Scheme}://{Request.Host}/api/v1/document-share-links/" +
            $"{Uri.EscapeDataString(result.Value.Token)}/claim";

        var response = new DocumentShareLinkResponse
        {
            Id = result.Value.Id,
            DocumentId = result.Value.DocumentId,
            Permission = result.Value.Permission,
            Link = claimLink,
            ExpiresAtUtc = result.Value.ExpiresAtUtc
        };

        return Created(claimLink, response);
    }
}
