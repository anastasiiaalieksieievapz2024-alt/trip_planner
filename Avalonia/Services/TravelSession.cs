using System;
using System.Threading;
using System.Threading.Tasks;
using TripPlanner.Avalonia.Models;

namespace TripPlanner.Avalonia.Services;

internal sealed class TravelSession : IRouteService
{
    public TravelApi? Api { get; set; }

    private TravelApi Current => Api ?? throw new InvalidOperationException("Увійдіть, щоб працювати з маршрутами.");

    public Task<ApiRoute> ReadAsync(int id, CancellationToken cancellationToken) => Current.ReadRouteAsync(id, cancellationToken);
    public Task<int> SaveAsync(int? id, ApiRouteUpdate route) => Current.SaveRouteAsync(id, route);
    public Task<int> SaveToMyRoutesAsync(int id) => Current.SaveToMyRoutesAsync(id);
    public Task DeleteAsync(int id) => Current.DeleteRouteAsync(id);
    public Task ShareAsync(int id, bool isShared) => Current.ShareRouteAsync(id, isShared);
    public Task<TravelRoute> SavePointAsync(TravelRoute route, RoutePoint? previous, RoutePoint? edited,
        CancellationToken cancellationToken) => Current.SavePointAsync(route, previous, edited, cancellationToken);
}
