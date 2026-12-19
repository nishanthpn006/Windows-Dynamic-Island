using Island.Core.Layout;

namespace Island.Core.Display;

/// <summary>What is known about the window in front. Bounds are in virtual-screen pixels.</summary>
public sealed record WindowSnapshot(
    PixelRect Bounds, bool IsVisible, bool IsCloaked, bool IsShellWindow, bool IsOwnProcess, bool IsMaximizedWithCaption);

public static class FullscreenRule
{
    /// <summary>True when another program's window covers the whole of the island's monitor.</summary>
    public static bool IsFullscreen(WindowSnapshot window, DisplayInfo islandDisplay)
    {
        // A maximised window can overhang the monitor, so size alone would count it.
        if (!window.IsVisible || window.IsCloaked || window.IsShellWindow || window.IsOwnProcess
            || window.IsMaximizedWithCaption)
            return false;

        PixelRect w = window.Bounds, screen = islandDisplay.Bounds;
        return w.X <= screen.X && w.Y <= screen.Y
            && w.X + w.Width >= screen.X + screen.Width && w.Y + w.Height >= screen.Y + screen.Height;
    }
}
