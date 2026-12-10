using System;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using TripPlanner.Avalonia.Mapping;
using TripPlanner.Avalonia.Services;
using TripPlanner.Avalonia.ViewModels;
using TripPlanner.Avalonia.Views;

namespace TripPlanner.Avalonia.Composition;

internal static class WorkspaceComposition
{
    internal static ServiceProvider Create()
    {
        var services = new ServiceCollection();
        services.AddSingleton<MainWindow>();
        services.AddSingleton(_ => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(20),
        });
        services.AddSingleton<TravelSession>();
        // Обидві реєстрації повертають ту саму сесію, щоб команди працювали з поточним TravelApi.
        services.AddSingleton<IRouteService>(provider => provider.GetRequiredService<TravelSession>());
        services.AddSingleton<IRouteMapper, RouteMapper>();
        services.AddSingleton<IRoutePointDialog>(provider => new RoutePointDialog(provider.GetRequiredService<MainWindow>()));
        services.AddSingleton<IWorkspaceDialog>(provider => new WorkspaceDialog(provider.GetRequiredService<MainWindow>()));
        services.AddSingleton(provider => new RoutesViewModel([], provider.GetRequiredService<IRoutePointDialog>(),
            provider.GetRequiredService<IRouteService>(), provider.GetRequiredService<IRouteMapper>()));
        services.AddSingleton(_ => new TripsViewModel([]));
        services.AddSingleton(provider => new MainViewModel(
            provider.GetRequiredService<RoutesViewModel>(), provider.GetRequiredService<TripsViewModel>(),
            provider.GetRequiredService<IWorkspaceDialog>(), provider.GetRequiredService<TravelSession>(),
            provider.GetRequiredService<HttpClient>()));
        return services.BuildServiceProvider();
    }
}
