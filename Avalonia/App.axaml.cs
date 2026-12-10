using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using TripPlanner.Avalonia.Composition;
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
            var services = WorkspaceComposition.Create();
            var window = services.GetRequiredService<MainWindow>();
            window.DataContext = services.GetRequiredService<MainViewModel>();
            desktop.Exit += (_, _) => services.Dispose();
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
