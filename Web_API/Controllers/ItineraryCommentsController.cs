using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Web_API.Authorization;
using Web_API.Contracts;
using Web_API.Services;

namespace Web_API.Controllers;

[ApiController]
[Route("api/trips/{tripId:int}/itinerary/{itemId:int}/comments")]
[Produces("application/json")]
public sealed class ItineraryCommentsController(CommentService comments) : ControllerBase
{
    [HttpGet, Authorize(Policy = AuthorizationPolicies.ReadComments)]
    [ProducesResponseType<IReadOnlyList<ItineraryItemCommentReadDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ItineraryItemCommentReadDto>>> Get(
        int tripId, int itemId, CancellationToken ct)
    {
        var result = await comments.GetItemCommentsAsync(User, tripId, itemId, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost, Authorize(Policy = AuthorizationPolicies.CreateComments), Consumes("application/json")]
    [ProducesResponseType<ItineraryItemCommentReadDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ItineraryItemCommentReadDto>> Add(
        int tripId, int itemId, [FromBody] TripCommentWriteDto request, CancellationToken ct)
    {
        var result = await comments.AddItemCommentAsync(User, tripId, itemId, request.Content, ct);
        return result is null ? NotFound() :
            CreatedAtAction(nameof(Get), new { tripId, itemId }, result);
    }
}
