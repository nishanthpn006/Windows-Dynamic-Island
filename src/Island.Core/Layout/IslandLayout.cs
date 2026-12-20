using Island.Core.Settings;

namespace Island.Core.Layout;

/// <summary>The pill's size in DIPs at one moment of a transition.</summary>
public sealed record PillShape(double Width, double Height, double TopGap, double TopRadius, double BottomRadius);

public static class IslandLayout
{
    public const double CollapsedWidth = 200, CollapsedHeight = 36, ExpandedWidth = 460, ExpandedHeight = 160;
    public const double CollapsedRadius = 18, ExpandedRadius = 28;
    /// <summary>The icon row, and the height of each section including it.</summary>
    public const double TabRowHeight = 32, MediaHeight = 196, HomeHeight = 244, TallHeight = 248;
    public const double TopGap = 8;

    /// <summary>A notification on its own is a small pill; lyrics are a wider, shorter island.</summary>
    public const double AlertWidth = 400, AlertHeight = 64, LyricsWidth = 540, LyricsHeight = 156;

    /// <summary>Margin kept around the pill for antialiasing and spring overshoot.</summary>
    public const double Slack = 8;

    /// <summary>The largest the island may be set to be.</summary>
    public const double MaxSize = 1.2;

    /// <summary>The window never resizes; only the pill inside it does. It has room for the largest size.</summary>
    public const double WindowWidth = LyricsWidth * MaxSize + 40, WindowHeight = TopGap + TallHeight * MaxSize + 32;

    public static double TabHeight(IslandTab tab) => tab switch
    {
        IslandTab.Home => MediaHeight,
        IslandTab.Notifications or IslandTab.Communication => TallHeight,
        _ => HomeHeight,
    };

    public static PillShape Shape(
        IslandMode mode, double progress, double expandedHeight = ExpandedHeight, double expandedRadius = ExpandedRadius,
        double expandedWidth = ExpandedWidth)
    {
        double radius = Lerp(CollapsedRadius, expandedRadius, progress);
        bool notch = mode == IslandMode.Notch; // hangs from the screen edge: no gap, square top
        return new PillShape(
            Lerp(CollapsedWidth, expandedWidth, progress),
            Lerp(CollapsedHeight, expandedHeight, progress),
            notch ? 0 : TopGap, notch ? 0 : radius, radius);

        static double Lerp(double from, double to, double t) => Math.Max(0, from + (to - from) * t);
    }

    /// <summary>The part of the window, in window pixels, that is drawn and receives clicks.</summary>
    /// <param name="size">The chosen island size; the gap to the screen edge stays as it is.</param>
    public static PixelRect Region(PillShape shape, PixelRect window, double scale, double size = 1)
    {
        double half = (shape.Width * size / 2 + Slack) * scale;
        int left = (int)Math.Floor(window.Width / 2.0 - half);
        int right = (int)Math.Ceiling(window.Width / 2.0 + half);
        int bottom = (int)Math.Ceiling((shape.TopGap + shape.Height * size + Slack) * scale);
        return new PixelRect(left, 0, right - left, bottom);
    }

    /// <summary>Where a pointer opens the closed island: around the top centre, larger or smaller as chosen.</summary>
    public static PixelRect HoverArea(IslandMode mode, PixelRect window, double scale, int percent, double size = 1)
    {
        var closed = Region(Shape(mode, 0), window, scale, size);
        int width = (int)Math.Round(closed.Width * percent / 100.0);
        int height = (int)Math.Round(closed.Height * percent / 100.0);
        return new PixelRect((window.Width - width) / 2, 0, width, height);
    }
}
