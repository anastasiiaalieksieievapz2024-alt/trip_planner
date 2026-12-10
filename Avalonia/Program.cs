using Avalonia;
using System;

namespace TripPlanner.Avalonia;

sealed class Program
{
    // До запуску програми Avalonia, сторонні API та SynchronizationContext ще не налаштовані.
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    // Налаштування Avalonia використовує також візуальний редактор.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
