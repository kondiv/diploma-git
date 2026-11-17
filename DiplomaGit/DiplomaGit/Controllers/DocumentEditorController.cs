using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/documents/{documentId:guid}/editor")]
public sealed class DocumentEditorController(IDocumentService documents) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(DocumentEditorResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentEditorResponse>> Get(Guid documentId, CancellationToken cancellationToken)
    {
        var result = await documents.GetEditorAsync(documentId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpPost]
    [DisableRequestSizeLimit]
    [ProducesResponseType(typeof(DocumentEditorResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentEditorResponse>> Edit(Guid documentId, EditDocumentRequest request, CancellationToken cancellationToken)
    {
        var result = await documents.EditAsync(documentId, request, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }
}
