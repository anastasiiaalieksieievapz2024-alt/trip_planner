using System.Threading.Tasks;
using Avalonia.Controls;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.ViewModels;
using TripPlanner.Avalonia.Views;

namespace TripPlanner.Avalonia.Services;

internal sealed class RoutePointDialog(Window owner) : IRoutePointDialog
{
    public Task<RoutePoint?> EditAsync(RoutePoint? point)
    {
        var dialog = new RoutePointWindow(new RoutePointEditorViewModel(point));
        return dialog.ShowDialog<RoutePoint?>(owner);
    }
}
