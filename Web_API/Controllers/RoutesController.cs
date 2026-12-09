using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Web_API.Authorization;
using Web_API.Contracts;
using Web_API.Services;

namespace Web_API.Controllers;

[ApiController]
[Route("api/routes")]
[Produces("application/json")]
public sealed class RoutesController(RouteService routes, CommentService comments) : ControllerBase
{
    /// <summary>Lists routes visible to the authenticated user.</summary>
    [HttpGet, Authorize(Policy = AuthorizationPolicies.ReadRoutes)]
    [ProducesResponseType<IReadOnlyList<RouteReadDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RouteReadDto>>> List(CancellationToken ct) => Ok(await routes.ListAsync(User, ct));

    /// <summary>Reads a visible template or trip route and its accessible points.</summary>
    [HttpGet("{id:int}"), Authorize(Policy = AuthorizationPolicies.ReadRoutes)]
    [ProducesResponseType<RouteReadDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RouteReadDto>> Get(int id, CancellationToken ct)
    {
        var route = await routes.GetAsync(User, id, ct);
        return route is null ? NotFound() : Ok(route);
    }

    /// <summary>Creates a route template and its ordered points.</summary>
    [HttpPost, Authorize(Policy = AuthorizationPolicies.CreateRoutes), Consumes("application/json")]
    [ProducesResponseType<RouteReadDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RouteReadDto>> Create([FromBody] RouteWriteDto request, CancellationToken ct)
    {
        var route = await routes.CreateAsync(User, request, ct);
        return CreatedAtAction(nameof(Get), new { id = route.RouteId }, route);
    }

    /// <summary>Copies a visible route and its points to a private template owned by the caller.</summary>
    [HttpPost("{id:int}/copy")]
    [Authorize(Policy = AuthorizationPolicies.ReadRoutes)]
    [Authorize(Policy = AuthorizationPolicies.ReadItinerary)]
    [Authorize(Policy = AuthorizationPolicies.CreateRoutes)]
    [ProducesResponseType<RouteReadDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RouteReadDto>> Copy(int id, CancellationToken ct)
    {
        var route = await routes.CopyAsync(User, id, ct);
        return route is null ? NotFound() : CreatedAtAction(nameof(Get), new { id = route.RouteId }, route);
    }

    /// <summary>Updates route details and optionally replaces a template's points.</summary>
    [HttpPut("{id:int}"), Authorize(Policy = AuthorizationPolicies.ReadRoutes), Consumes("application/json")]
    [ProducesResponseType<RouteReadDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RouteReadDto>> Update(int id, [FromBody] RouteWriteDto request, CancellationToken ct)
    {
        var route = await routes.UpdateAsync(User, id, request, ct);
        return route is null ? NotFound() : Ok(route);
    }

    /// <summary>Deletes an owned route.</summary>
    [HttpDelete("{id:int}"), Authorize(Policy = AuthorizationPolicies.ReadRoutes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await routes.DeleteAsync(User, id, ct) ? NoContent() : NotFound();

    /// <summary>Returns a route link. A template owner may also change its visibility.</summary>
    [HttpPost("{id:int}/share"), Authorize(Policy = AuthorizationPolicies.ShareRoutes), Consumes("application/json")]
    [ProducesResponseType<ShareRouteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ShareRouteResponse>> Share(int id, [FromBody] ShareRouteDto request, CancellationToken ct)
    {
        var route = await routes.ShareAsync(User, id, request.IsShared, ct);
        return route is null ? NotFound() : Ok(new ShareRouteResponse(route.RouteId, route.IsShared,
            Url.Action(nameof(Get), new { id })!));
    }

    [HttpGet("{id:int}/comments"), Authorize(Policy = AuthorizationPolicies.ReadComments)]
    [ProducesResponseType<IReadOnlyList<RouteCommentReadDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<RouteCommentReadDto>>> GetComments(int id, CancellationToken ct)
    {
        var result = await comments.GetRouteCommentsAsync(User, id, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("{id:int}/comments"), Authorize(Policy = AuthorizationPolicies.CreateComments), Consumes("application/json")]
    [ProducesResponseType<RouteCommentReadDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RouteCommentReadDto>> AddComment(
        int id, [FromBody] TripCommentWriteDto request, CancellationToken ct)
    {
        var result = await comments.AddRouteCommentAsync(User, id, request.Content, ct);
        return result is null ? NotFound() :
            CreatedAtAction(nameof(GetComments), new { id }, result);
    }

    /// <summary>Lists comments on a point of a visible route template.</summary>
    [HttpGet("{id:int}/points/{pointId:int}/comments"), Authorize(Policy = AuthorizationPolicies.ReadComments)]
    [ProducesResponseType<IReadOnlyList<ItineraryItemCommentReadDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ItineraryItemCommentReadDto>>> GetPointComments(
        int id, int pointId, CancellationToken ct)
    {
        var result = await comments.GetTemplatePointCommentsAsync(User, id, pointId, ct);
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Adds a comment to a point of a visible route template.</summary>
    [HttpPost("{id:int}/points/{pointId:int}/comments"), Authorize(Policy = AuthorizationPolicies.CreateComments)]
    [ProducesResponseType<ItineraryItemCommentReadDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ItineraryItemCommentReadDto>> AddPointComment(
        int id, int pointId, [FromBody] TripCommentWriteDto request, CancellationToken ct)
    {
        var result = await comments.AddTemplatePointCommentAsync(User, id, pointId, request.Content, ct);
        return result is null ? NotFound() : CreatedAtAction(nameof(GetPointComments), new { id, pointId }, result);
    }
}
