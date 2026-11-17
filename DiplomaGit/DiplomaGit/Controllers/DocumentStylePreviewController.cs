using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Documents;
using DiplomaGit.Domain.Documents;
using ErrorOr;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/document-styles/preview")]
public sealed class DocumentStylePreviewController(IDocumentPaginator paginator) : ControllerBase
{
    [HttpPost]
    public ActionResult<PreviewResponse> Preview(PreviewDocumentStyleRequest request, CancellationToken cancellationToken)
    {
        try
        {
            DocumentDefinitionValidator.Validate(request.Definition);
            var content = DocumentPreviewContent.Create();
            var layout = paginator.Calculate(content, request.Definition, cancellationToken);
            return Ok(new PreviewResponse(DocumentEditorProjection.Render(content, layout, request.Definition)));
        }
        catch (ArgumentException exception)
        {
            return this.Problem([Error.Validation("Documents.StylePreview", exception.Message)]);
        }
    }

    public sealed record PreviewResponse(string Html);
}
