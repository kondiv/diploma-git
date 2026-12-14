using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v1/documents/{documentId:guid}/versions")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
public sealed class DocumentVersionsController(IDocumentService documents) : ControllerBase
{
    /// <summary>Список версий от последней к первой и контрольная сумма рабочей копии.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(DocumentHistoryResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentHistoryResponse>> List(Guid documentId, CancellationToken cancellationToken)
    {
        var result = await documents.ListVersionsAsync(documentId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Фиксирует текущий DOCX как новую версию, если рабочий файл и родитель не изменились.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(DocumentVersionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentVersionResponse>> Create(
        Guid documentId, CreateDocumentVersionRequest request, CancellationToken cancellationToken)
    {
        var result = await documents.CreateVersionAsync(documentId, request, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Текстовое представление выбранной версии без изменения рабочей копии.</summary>
    [HttpGet("{versionId}/preview")]
    [ProducesResponseType(typeof(DocumentContent), StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentContent>> Preview(
        Guid documentId, string versionId, CancellationToken cancellationToken)
    {
        var result = await documents.PreviewVersionAsync(documentId, versionId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    /// <summary>Исходные байты DOCX из выбранного коммита.</summary>
    [HttpGet("{versionId}/download")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Download(
        Guid documentId, string versionId, CancellationToken cancellationToken)
    {
        var result = await documents.DownloadVersionAsync(documentId, versionId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors)
            : File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }
}
