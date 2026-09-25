using System.Security.Claims;
using DiplomaGit.Application.Styles;
using DiplomaGit.Application.Styles.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaGit.Api.Controllers;

[ApiController]
[Route("documents/{documentId:guid}/styles")]
[Authorize]
public sealed class StylesController(IStylesService stylesService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<GetStylesResponse>> GetStyles(Guid documentId, CancellationToken ct)
    {
        var result = await stylesService.GetStylesAsync(documentId, CurrentUserId, ct);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StyleDetailsResponse>> GetStyle(Guid documentId, Guid id, CancellationToken ct)
    {
        var result = await stylesService.GetStyleAsync(documentId, id, CurrentUserId, ct);
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<CreateStyleResponse>> CreateStyle(
        Guid documentId, [FromBody] CreateStyleRequest request, CancellationToken ct)
    {
        var result = await stylesService.CreateStyleAsync(documentId, CurrentUserId, request, ct);
        return CreatedAtAction(nameof(GetStyle), new { documentId, id = result.Id }, result);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UpdateStyleResponse>> UpdateStyle(
        Guid documentId, Guid id, [FromBody] UpdateStyleRequest request, CancellationToken ct)
    {
        var result = await stylesService.UpdateStyleAsync(documentId, id, CurrentUserId, request, ct);
        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteStyle(Guid documentId, Guid id, CancellationToken ct)
    {
        await stylesService.DeleteStyleAsync(documentId, id, CurrentUserId, ct);
        return NoContent();
    }

    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}