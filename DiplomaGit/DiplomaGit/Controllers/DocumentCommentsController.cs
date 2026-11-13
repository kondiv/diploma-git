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
[Route("api/v1/documents/{documentId:guid}/comments")]
public sealed class DocumentCommentsController(IDocumentCommentService comments) : ControllerBase
{
    [HttpGet("{commentId:guid}/replies")]
    [ProducesResponseType(typeof(CommentRepliesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Replies(Guid documentId, Guid commentId, [FromQuery] GetCommentRepliesRequest request, CancellationToken cancellationToken)
    {
        var result = await comments.ListRepliesAsync(documentId, commentId, request, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpPost("{commentId:guid}/replies")]
    [ProducesResponseType(typeof(CommentReplyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reply(Guid documentId, Guid commentId, [FromBody] CreateCommentReplyRequest request, CancellationToken cancellationToken)
    {
        var result = await comments.ReplyAsync(documentId, commentId, request, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyCollection<DocumentCommentResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyCollection<DocumentCommentResponse>>> List(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var result = await comments.ListAsync(documentId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpPost]
    [ProducesResponseType(typeof(DocumentCommentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentCommentResponse>> Create(
        Guid documentId,
        [FromBody] CreateDocumentCommentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await comments.CreateAsync(documentId, request, cancellationToken);

        return result.IsError
            ? this.Problem(result.Errors)
            : Created(
                $"/api/v1/documents/{documentId}/comments/{result.Value.Id}",
                result.Value);
    }

    /// <summary>Close the discussion independently from publishing a message.</summary>
    [HttpPost("{commentId:guid}/resolve")]
    [ProducesResponseType(typeof(DocumentCommentResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentCommentResponse>> Resolve(
        Guid documentId,
        Guid commentId,
        CancellationToken cancellationToken)
    {
        var result = await comments.ResolveAsync(documentId, commentId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpPost("{commentId:guid}/reopen")]
    [ProducesResponseType(typeof(DocumentCommentResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentCommentResponse>> Reopen(
        Guid documentId,
        Guid commentId,
        CancellationToken cancellationToken)
    {
        var result = await comments.ReopenAsync(documentId, commentId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : Ok(result.Value);
    }

    [HttpDelete("{commentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        Guid documentId,
        Guid commentId,
        CancellationToken cancellationToken)
    {
        var result = await comments.DeleteAsync(documentId, commentId, cancellationToken);
        return result.IsError ? this.Problem(result.Errors) : NoContent();
    }
}
