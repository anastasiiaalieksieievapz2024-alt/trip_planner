using System.Threading;
using System.Threading.Tasks;
using TripPlanner.Avalonia.Models;

namespace TripPlanner.Avalonia.Services;

internal interface IRouteService
{
    Task<ApiRoute> ReadAsync(int id, CancellationToken cancellationToken);
    Task<int> SaveAsync(int? id, ApiRouteUpdate route);
    Task<int> SaveToMyRoutesAsync(int id);
    Task DeleteAsync(int id);
    Task ShareAsync(int id, bool isShared);
    Task<TravelRoute> SavePointAsync(TravelRoute route, RoutePoint? previous, RoutePoint? edited,
        CancellationToken cancellationToken);
}
