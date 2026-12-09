using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using TripPlanner.Avalonia.Services;
using TripPlanner.Avalonia.ViewModels;
using TripPlanner.Avalonia.Views;

namespace TripPlanner.Avalonia;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            window.DataContext = new MainViewModel(
                new RoutesViewModel([], new RoutePointDialog(window)),
                new TripsViewModel([]),
                new WorkspaceDialog(window));
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
