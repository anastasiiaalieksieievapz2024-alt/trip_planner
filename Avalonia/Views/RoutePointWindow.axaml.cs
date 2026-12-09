using Avalonia.Controls;
using Avalonia.Interactivity;
using TripPlanner.Avalonia.ViewModels;

namespace TripPlanner.Avalonia.Views;

public partial class RoutePointWindow : Window
{
    public RoutePointWindow() => InitializeComponent();

    internal RoutePointWindow(RoutePointEditorViewModel editor) : this()
    {
        DataContext = editor;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();

    private void Save(object? sender, RoutedEventArgs e)
    {
        if (DataContext is RoutePointEditorViewModel editor && editor.CreateResult() is { } point)
        {
            Close(point);
        }
    }
}
