using Avalonia.Controls;
using TripPlanner.Avalonia.ViewModels;

namespace TripPlanner.Avalonia.Views;

public partial class RoutePointWindow : Window
{
    public RoutePointWindow() => InitializeComponent();

    internal RoutePointWindow(RoutePointEditorViewModel editor) : this()
    {
        DataContext = editor;
        editor.CloseRequested += Close;
        Closed += (_, _) => editor.CloseRequested -= Close;
    }
}
