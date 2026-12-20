using Island.Core.Settings;
using Island.Platform.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Color = global::Windows.UI.Color;
using Point = global::Windows.Foundation.Point;

namespace Island.App.Island;

/// <summary>
/// The island's three looks. Every part draws with the same few brushes, so recolouring those changes
/// the whole island at once. Glass is see-through but not blurred: Windows offers no blur behind a
/// shape like this one. With Windows' transparency effects off it is drawn solid.
/// </summary>
internal static class IslandThemes
{
    private static readonly string[] Keys =
        ["IslandTileBrush", "IslandTileHoverBrush", "IslandTilePressedBrush", "IslandStrokeBrush", "IslandChipIconBrush"];

    /// <summary>Recolours the shared brushes and returns the island's surface.</summary>
    public static Brush Apply(IslandTheme theme)
    {
        bool glass = theme == IslandTheme.Glass && TransparencyPreference.Enabled;
        uint[] colors = theme switch
        {
            IslandTheme.Graphite => [0xFF333338, 0xFF3E3E44, 0xFF4A4A51, 0x24FFFFFF, 0xFF45454B],
            IslandTheme.Glass when glass => [0x1CFFFFFF, 0x2AFFFFFF, 0x38FFFFFF, 0x3DFFFFFF, 0x26FFFFFF],
            IslandTheme.Glass => [0xFF26262B, 0xFF313137, 0xFF3C3C43, 0x33FFFFFF, 0xFF36363C],
            _ => [0xFF1B1B1D, 0xFF27272A, 0xFF323236, 0x14FFFFFF, 0xFF2E2E31],
        };
        for (int i = 0; i < Keys.Length; i++)
            ((SolidColorBrush)Application.Current.Resources[Keys[i]]).Color = Argb(colors[i]);

        return theme switch
        {
            IslandTheme.Graphite => Shade(0xFC2A2A2F, 0xFC19191C),
            IslandTheme.Glass when glass => Shade(0xE22A2A33, 0xEA0E0E13),
            IslandTheme.Glass => Shade(0xFF202027, 0xFF121217),
            _ => Shade(0xFF080808, 0xFF050505),
        };
    }

    private static Color Argb(uint c) => Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c);

    private static LinearGradientBrush Shade(uint top, uint bottom)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        brush.GradientStops.Add(new GradientStop { Color = Argb(top), Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = Argb(bottom), Offset = 1 });
        return brush;
    }
}
