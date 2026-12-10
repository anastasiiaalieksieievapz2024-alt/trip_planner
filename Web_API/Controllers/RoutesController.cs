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
    /// <summary>Повертає список маршрутів, доступних автентифікованому користувачеві.</summary>
    [HttpGet, Authorize(Policy = AuthorizationPolicies.ReadRoutes)]
    [ProducesResponseType<IReadOnlyList<RouteReadDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RouteReadDto>>> List(CancellationToken ct) => Ok(await routes.ListAsync(User, ct));

    /// <summary>Повертає доступний шаблон або маршрут подорожі та видимі користувачеві точки.</summary>
    [HttpGet("{id:int}"), Authorize(Policy = AuthorizationPolicies.ReadRoutes)]
    [ProducesResponseType<RouteReadDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RouteReadDto>> Get(int id, CancellationToken ct)
    {
        var route = await routes.GetAsync(User, id, ct);
        return route is null ? NotFound() : Ok(route);
    }

    /// <summary>Створює шаблон маршруту з упорядкованими точками.</summary>
    [HttpPost, Authorize(Policy = AuthorizationPolicies.CreateRoutes), Consumes("application/json")]
    [ProducesResponseType<RouteReadDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RouteReadDto>> Create([FromBody] RouteWriteDto request, CancellationToken ct)
    {
        var route = await routes.CreateAsync(User, request, ct);
        return CreatedAtAction(nameof(Get), new { id = route.RouteId }, route);
    }

    /// <summary>Копіює доступний маршрут із точками у приватний шаблон поточного користувача.</summary>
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

    /// <summary>Оновлює відомості про маршрут і замінює точки шаблону, якщо їх передано в запиті.</summary>
    [HttpPut("{id:int}"), Authorize(Policy = AuthorizationPolicies.ReadRoutes), Consumes("application/json")]
    [ProducesResponseType<RouteReadDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RouteReadDto>> Update(int id, [FromBody] RouteWriteDto request, CancellationToken ct)
    {
        var route = await routes.UpdateAsync(User, id, request, ct);
        return route is null ? NotFound() : Ok(route);
    }

    /// <summary>Видаляє маршрут, який належить поточному користувачеві.</summary>
    [HttpDelete("{id:int}"), Authorize(Policy = AuthorizationPolicies.ReadRoutes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await routes.DeleteAsync(User, id, ct) ? NoContent() : NotFound();

    /// <summary>Повертає посилання на маршрут. Власник шаблону також може змінити його видимість.</summary>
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

    /// <summary>Повертає коментарі до точки доступного шаблону маршруту.</summary>
    [HttpGet("{id:int}/points/{pointId:int}/comments"), Authorize(Policy = AuthorizationPolicies.ReadComments)]
    [ProducesResponseType<IReadOnlyList<ItineraryItemCommentReadDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ItineraryItemCommentReadDto>>> GetPointComments(
        int id, int pointId, CancellationToken ct)
    {
        var result = await comments.GetTemplatePointCommentsAsync(User, id, pointId, ct);
        return result is null ? NotFound() : Ok(result);
    }

    /// <summary>Додає коментар до точки доступного шаблону маршруту.</summary>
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
