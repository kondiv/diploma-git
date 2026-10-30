using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Produces("application/json")]
[Route("api/v1/groups/{groupId:guid}/document-templates")]
public sealed class GroupDocumentTemplatesController(IDocumentTemplateService templates) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(DocumentTemplateResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DocumentTemplateResponse>> Create(Guid groupId, SaveDocumentTemplateRequest request, CancellationToken cancellationToken)
    {
        var result = await templates.CreateAsync(groupId, request, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Created("/api/v1/document-templates?groupId=" + groupId, result.Value);
    }
}
