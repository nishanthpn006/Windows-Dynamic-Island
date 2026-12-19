using Island.Core.Layout;
using Island.Core.Settings;

namespace Island.Core.Display;

/// <summary>One monitor. Bounds are in virtual-screen pixels, which may be negative.</summary>
public sealed record DisplayInfo(string Id, PixelRect Bounds, double Scale, bool IsPrimary);

/// <summary>Decides where the island window goes.</summary>
public sealed class DisplayPlacement
{
    private PixelRect? _last;

    /// <summary>
    /// The saved monitor, else the primary. An unplugged one falls back and the setting is left alone.
    /// </summary>
    public static DisplayInfo? Choose(IReadOnlyList<DisplayInfo> displays, IslandSettings settings) =>
        displays.FirstOrDefault(d => d.Id == settings.MonitorId)
            ?? displays.FirstOrDefault(d => d.IsPrimary)
            ?? displays.FirstOrDefault();

    /// <param name="displays">May be empty for a moment while Windows rearranges monitors.</param>
    public PixelRect Place(
        IReadOnlyList<DisplayInfo> displays, IslandSettings settings, double widthDip, double heightDip)
    {
        var display = Choose(displays, settings);
        if (display is null)
            return _last ?? new PixelRect(0, 0, (int)widthDip, (int)heightDip);

        var screen = display.Bounds;
        int width = Pixels(widthDip), height = Pixels(heightDip);
        int x = screen.X + (screen.Width - width) / 2 + Pixels(settings.HorizontalOffset);
        // A notch hangs from the screen edge, so it has no vertical offset.
        int y = screen.Y + (settings.Mode == IslandMode.Notch ? 0 : Pixels(settings.VerticalOffset));

        var placed = new PixelRect(Clamp(x, screen.X, screen.Width - width), Clamp(y, screen.Y, screen.Height - height),
            width, height);
        _last = placed;
        return placed;

        int Pixels(double dip) => (int)Math.Round(dip * display.Scale);
        static int Clamp(int value, int start, int room) => Math.Clamp(value, start, start + Math.Max(0, room));
    }
}
