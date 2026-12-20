using Island.Core.Settings;

namespace Island.Core.Layout;

/// <summary>The pill's size in DIPs at one moment of a transition.</summary>
public sealed record PillShape(double Width, double Height, double TopGap, double TopRadius, double BottomRadius);

public static class IslandLayout
{
    public const double CollapsedWidth = 200, CollapsedHeight = 36, ExpandedWidth = 420, ExpandedHeight = 160;
    public const double CollapsedRadius = 18, ExpandedRadius = 32;
    /// <summary>The row of tabs, the Home tab with it, and the tabs that hold lists.</summary>
    public const double TabRowHeight = 32, HomeHeight = TabRowHeight + ExpandedHeight, TallHeight = 336;
    public const double TopGap = 8;

    /// <summary>Margin kept around the pill for antialiasing and spring overshoot.</summary>
    public const double Slack = 8;

    /// <summary>The window never resizes; only the pill inside it does.</summary>
    public const double WindowWidth = ExpandedWidth + 40, WindowHeight = TopGap + TallHeight + 32;

    public static PillShape Shape(IslandMode mode, double progress, double expandedHeight = ExpandedHeight)
    {
        double radius = Lerp(CollapsedRadius, ExpandedRadius, progress);
        bool notch = mode == IslandMode.Notch; // hangs from the screen edge: no gap, square top
        return new PillShape(
            Lerp(CollapsedWidth, ExpandedWidth, progress),
            Lerp(CollapsedHeight, expandedHeight, progress),
            notch ? 0 : TopGap, notch ? 0 : radius, radius);

        static double Lerp(double from, double to, double t) => Math.Max(0, from + (to - from) * t);
    }

    /// <summary>The part of the window, in window pixels, that is drawn and receives clicks.</summary>
    public static PixelRect Region(PillShape shape, PixelRect window, double scale)
    {
        double half = (shape.Width / 2 + Slack) * scale;
        int left = (int)Math.Floor(window.Width / 2.0 - half);
        int right = (int)Math.Ceiling(window.Width / 2.0 + half);
        int bottom = (int)Math.Ceiling((shape.TopGap + shape.Height + Slack) * scale);
        return new PixelRect(left, 0, right - left, bottom);
    }
}
