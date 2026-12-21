using Island.Core.Layout;

namespace Island.Core.Display;

/// <summary>
/// Where the floating notification goes: the top centre, where the island hangs. An open island is already
/// there, so the pill then drops below it instead of landing on it.
/// </summary>
public static class NotificationPlacement
{
    /// <param name="clearanceDip">How far down the top of the pill must start, measured from the screen's edge.</param>
    public static PixelRect TopCentre(DisplayInfo display, double widthDip, double heightDip, double clearanceDip)
    {
        int width = Pixels(widthDip), height = Pixels(heightDip);
        var screen = display.Bounds;
        int x = Math.Max(screen.X, screen.X + (screen.Width - width) / 2);
        return new PixelRect(x, screen.Y + Pixels(clearanceDip), width, height);

        int Pixels(double dip) => (int)Math.Round(dip * display.Scale);
    }
}
