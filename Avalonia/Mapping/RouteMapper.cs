using Riok.Mapperly.Abstractions;
using TripPlanner.Avalonia.Models;

namespace TripPlanner.Avalonia.Mapping;

internal sealed record RouteEditModel(string Title, string? Notes);

internal interface IRouteMapper
{
    RouteEditModel ToEditor(ApiRoute source);
    ApiRouteUpdate ToUpdate(RouteEditModel source);
}

[Mapper]
internal sealed partial class RouteMapper : IRouteMapper
{
    [MapProperty(nameof(ApiRoute.Name), nameof(RouteEditModel.Title))]
    [MapProperty(nameof(ApiRoute.Description), nameof(RouteEditModel.Notes))]
    [MapperIgnoreSource(nameof(ApiRoute.RouteId))]
    [MapperIgnoreSource(nameof(ApiRoute.OwnerId))]
    [MapperIgnoreSource(nameof(ApiRoute.IsShared))]
    [MapperIgnoreSource(nameof(ApiRoute.TripId))]
    [MapperIgnoreSource(nameof(ApiRoute.Points))]
    public partial RouteEditModel ToEditor(ApiRoute source);

    [MapProperty(nameof(RouteEditModel.Title), nameof(ApiRouteUpdate.Name))]
    [MapProperty(nameof(RouteEditModel.Notes), nameof(ApiRouteUpdate.Description))]
    // Під час оновлення назви й опису API залишає точки без змін, якщо Points дорівнює null.
    [MapperIgnoreTarget(nameof(ApiRouteUpdate.Points))]
    public partial ApiRouteUpdate ToUpdate(RouteEditModel source);
}
