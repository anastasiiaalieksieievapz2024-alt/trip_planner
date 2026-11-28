using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Web_API.Authorization;
using Web_API.Contracts;
using Web_API.Services;

namespace Web_API.Controllers;

[ApiController]
[Route("api/comments")]
[Produces("application/json")]
public sealed class CommentsController(CommentService comments) : ControllerBase
{
    [HttpPut("{commentId}"), Authorize(Policy = AuthorizationPolicies.UpdateComments), Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Update(
        string commentId, [FromBody] TripCommentWriteDto request, CancellationToken ct) =>
        await comments.MutateAsync(User, commentId, request.Content, ct)
            ? NoContent() : NotFound();

    [HttpDelete("{commentId}"), Authorize(Policy = AuthorizationPolicies.DeleteComments)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(string commentId, CancellationToken ct) =>
        await comments.MutateAsync(User, commentId, null, ct)
            ? NoContent() : NotFound();
}
