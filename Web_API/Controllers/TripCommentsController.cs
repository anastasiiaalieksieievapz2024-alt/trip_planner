using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Web_API.Authorization;
using Web_API.Contracts;
using Web_API.Services;

namespace Web_API.Controllers;

[ApiController]
[Route("api/trips/{tripId:int}/comments")]
[Produces("application/json")]
public sealed class TripCommentsController(ITripCommentService commentService) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.ReadComments)]
    public async Task<ActionResult<IReadOnlyList<TripCommentReadDto>>> GetComments(
        int tripId, CancellationToken cancellationToken)
    {
        var comments = await commentService.GetCommentsAsync(User, tripId, cancellationToken);
        return comments is null ? NotFound() : Ok(comments);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.CreateComments)]
    [Consumes("application/json")]
    public async Task<ActionResult<TripCommentReadDto>> AddComment(
        int tripId, [FromBody] TripCommentWriteDto request, CancellationToken cancellationToken)
    {
        var comment = await commentService.AddCommentAsync(User, tripId, request.Content, cancellationToken);
        return comment is null ? NotFound() : CreatedAtAction(nameof(GetComments), new { tripId }, comment);
    }

    [HttpPut("{commentId:int}")]
    [Authorize(Policy = AuthorizationPolicies.UpdateComments)]
    [Consumes("application/json")]
    public async Task<ActionResult<TripCommentReadDto>> UpdateComment(
        int tripId, int commentId, [FromBody] TripCommentWriteDto request, CancellationToken cancellationToken)
    {
        var comment = await commentService.UpdateCommentAsync(User, tripId, commentId, request.Content, cancellationToken);
        return comment is null ? NotFound() : Ok(comment);
    }

    [HttpDelete("{commentId:int}")]
    [Authorize(Policy = AuthorizationPolicies.DeleteComments)]
    public async Task<IActionResult> DeleteComment(int tripId, int commentId, CancellationToken cancellationToken) =>
        await commentService.DeleteCommentAsync(User, tripId, commentId, cancellationToken)
            ? NoContent() : NotFound();
}
