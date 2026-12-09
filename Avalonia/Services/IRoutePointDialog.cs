using System.Threading.Tasks;
using TripPlanner.Avalonia.Models;

namespace TripPlanner.Avalonia.Services;

internal interface IRoutePointDialog
{
    Task<RoutePoint?> EditAsync(RoutePoint? point);
}
