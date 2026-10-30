using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Produces("application/json")]
[Route("api/v1/document-templates")]
public sealed class DocumentTemplatesController(IDocumentTemplateService templates) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyCollection<DocumentTemplateResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<DocumentTemplateResponse>>> List([FromQuery] Guid? groupId, CancellationToken cancellationToken)
    {
        var result = await templates.ListAsync(groupId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpPost]
    [ProducesResponseType(typeof(DocumentTemplateResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DocumentTemplateResponse>> Create(SaveDocumentTemplateRequest request, CancellationToken cancellationToken)
    {
        var result = await templates.CreateAsync(null, request, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : CreatedAtAction(nameof(List), new { }, result.Value);
    }

    [HttpPut("{templateId:guid}")]
    [ProducesResponseType(typeof(DocumentTemplateResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DocumentTemplateResponse>> Update(Guid templateId, SaveDocumentTemplateRequest request, CancellationToken cancellationToken)
    {
        var result = await templates.UpdateAsync(templateId, request, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }
}
