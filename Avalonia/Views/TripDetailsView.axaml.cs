using Avalonia;
using Avalonia.Controls;

namespace TripPlanner.Avalonia.Views;

public partial class TripDetailsView : UserControl
{
    public TripDetailsView() => InitializeComponent();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && IsVisible && DetailsScroll is { } scroll)
        {
            scroll.Offset = Vector.Zero;
        }
    }
}
