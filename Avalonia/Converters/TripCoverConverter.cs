using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace TripPlanner.Avalonia.Converters;

public sealed class TripCoverConverter : IValueConverter
{
    private static readonly Dictionary<string, Bitmap> Images = new(StringComparer.Ordinal);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string path || string.IsNullOrWhiteSpace(path))
        {
            return null;
        }
        var name = path.StartsWith("/images/", StringComparison.Ordinal) ? path["/images/".Length..] : "";
        if (name.Length == 0 || name.IndexOfAny(['/', '\\', '?', '#']) >= 0 || !name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
        {
            name = "travel-05.jpg";
        }
        var asset = CoverUri(name);
        if (!AssetLoader.Exists(asset))
        {
            name = "travel-05.jpg";
            asset = CoverUri(name);
        }
        if (!Images.TryGetValue(name, out var image))
        {
            using var stream = AssetLoader.Open(asset);
            image = Bitmap.DecodeToWidth(stream, 700);
            Images.Add(name, image);
        }
        return image;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static Uri CoverUri(string fileName) => new($"avares://TripPlanner.Avalonia/Assets/Covers/{Uri.EscapeDataString(fileName)}");
}
