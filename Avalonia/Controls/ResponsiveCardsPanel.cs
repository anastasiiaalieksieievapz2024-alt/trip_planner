using System;
using Avalonia;
using Avalonia.Controls;

namespace TripPlanner.Avalonia.Controls;

public sealed class ResponsiveCardsPanel : Panel
{
    public static readonly StyledProperty<double> MinimumCardWidthProperty =
        AvaloniaProperty.Register<ResponsiveCardsPanel, double>(nameof(MinimumCardWidth), 235);
    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<ResponsiveCardsPanel, double>(nameof(Gap), 12);
    public static readonly StyledProperty<bool> FillRowProperty =
        AvaloniaProperty.Register<ResponsiveCardsPanel, bool>(nameof(FillRow));

    static ResponsiveCardsPanel() => AffectsMeasure<ResponsiveCardsPanel>(MinimumCardWidthProperty, GapProperty, FillRowProperty);

    public double MinimumCardWidth
    {
        get => GetValue(MinimumCardWidthProperty);
        set => SetValue(MinimumCardWidthProperty, value);
    }

    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    public bool FillRow
    {
        get => GetValue(FillRowProperty);
        set => SetValue(FillRowProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : Math.Max(1, MinimumCardWidth);
        var height = ArrangeRows(width, true);
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        ArrangeRows(finalSize.Width, false);
        return finalSize;
    }

    private double ArrangeRows(double width, bool measure)
    {
        var gap = Math.Max(0, Gap);
        var min = Math.Max(1, MinimumCardWidth);
        var columns = Math.Max(1, (int)((width + gap) / (min + gap)));
        if (FillRow && Children.Count > 0)
        {
            columns = Math.Min(columns, Children.Count);
        }
        var cellWidth = Math.Max(0, (width - (columns - 1) * gap) / columns);
        var y = 0d;
        for (var first = 0; first < Children.Count; first += columns)
        {
            var end = Math.Min(first + columns, Children.Count);
            var rowHeight = 0d;
            for (var index = first; index < end; index++)
            {
                var item = Children[index];
                if (measure)
                {
                    item.Measure(new Size(cellWidth, double.PositiveInfinity));
                }
                rowHeight = Math.Max(rowHeight, item.DesiredSize.Height);
            }
            if (!measure)
            {
                for (var index = first; index < end; index++)
                {
                    Children[index].Arrange(new Rect((index - first) * (cellWidth + gap), y, cellWidth, rowHeight));
                }
            }
            y += rowHeight + (end < Children.Count ? gap : 0);
        }
        return y;
    }
}
