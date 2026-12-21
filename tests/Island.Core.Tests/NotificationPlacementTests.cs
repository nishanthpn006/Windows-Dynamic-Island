using Island.Core.Display;
using Island.Core.Layout;

namespace Island.Core.Tests;

public class NotificationPlacementTests
{
    private static DisplayInfo Screen(int x, int width, int height, double scale) =>
        new("d", new PixelRect(x, 0, width, height), scale, IsPrimary: true);

    [Fact]
    public void The_floating_pill_is_centred_at_the_top()
    {
        var placed = NotificationPlacement.TopCentre(Screen(0, 1920, 1080, 1.25), 400, 100, 16);

        Assert.Equal((500, 125), (placed.Width, placed.Height));
        Assert.Equal(((1920 - 500) / 2, 20), (placed.X, placed.Y));
    }

    [Fact]
    public void An_open_island_pushes_it_down_below_the_island()
    {
        var placed = NotificationPlacement.TopCentre(Screen(0, 1920, 1080, 1.0), 400, 100, 250);

        Assert.Equal(250, placed.Y);
    }

    [Fact]
    public void It_follows_the_monitor_it_is_placed_on()
    {
        var placed = NotificationPlacement.TopCentre(Screen(1920, 2560, 1440, 1.0), 400, 100, 16);

        Assert.Equal((1920 + (2560 - 400) / 2, 16), (placed.X, placed.Y));
    }

    [Fact]
    public void A_narrow_screen_never_pushes_it_off_the_left_edge()
    {
        Assert.Equal(100, NotificationPlacement.TopCentre(Screen(100, 300, 400, 1.0), 400, 100, 16).X);
    }
}
