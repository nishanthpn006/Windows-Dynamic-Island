using Island.Core.Settings;
using Microsoft.UI.Xaml.Media;
using Color = global::Windows.UI.Color;
using Point = global::Windows.Foundation.Point;

namespace Island.App.Island;

/// <summary>The dark glass of the island: a faint top-to-bottom shade over near black.</summary>
internal static class IslandThemes
{
    public static Brush Surface(IslandTheme theme) => theme switch
    {
        IslandTheme.Graphite => Shade(Color.FromArgb(0xFC, 0x2A, 0x2A, 0x2F), Color.FromArgb(0xFC, 0x19, 0x19, 0x1C)),
        _ => Shade(Color.FromArgb(0xFF, 0x08, 0x08, 0x08), Color.FromArgb(0xFF, 0x05, 0x05, 0x05)),
    };

    private static LinearGradientBrush Shade(Color top, Color bottom)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        brush.GradientStops.Add(new GradientStop { Color = top, Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = bottom, Offset = 1 });
        return brush;
    }
}
