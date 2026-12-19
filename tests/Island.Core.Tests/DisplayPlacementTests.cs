using Island.Core.Display;
using Island.Core.Layout;
using Island.Core.Settings;

namespace Island.Core.Tests;

public class DisplayPlacementTests
{
    private static readonly DisplayInfo Primary = new("A", new PixelRect(0, 0, 1920, 1080), 1.0, true);
    private static readonly DisplayInfo Left = new("B", new PixelRect(-2560, -200, 2560, 1440), 1.5, false);
    private readonly DisplayPlacement _placement = new();

    private PixelRect Place(IslandSettings settings, params DisplayInfo[] displays) =>
        _placement.Place(displays, settings, 460, 200);

    [Theory]
    [InlineData(1.0, 730, 460, 200)]
    [InlineData(1.25, 672, 575, 250)]
    [InlineData(1.5, 615, 690, 300)]
    [InlineData(2.0, 500, 920, 400)]
    public void Is_centred_at_the_top_at_every_scale(double scale, int x, int width, int height) =>
        Assert.Equal(new PixelRect(x, 0, width, height), Place(new(), Primary with { Scale = scale }));

    [Fact]
    public void Uses_the_saved_monitor_even_left_of_and_above_the_primary() =>
        Assert.Equal(new PixelRect(-1625, -200, 690, 300), Place(new(MonitorId: "B"), Primary, Left));

    [Fact]
    public void Offsets_are_scaled_with_the_display() =>
        Assert.Equal(new PixelRect(-1475, -170, 690, 300),
            Place(new(MonitorId: "B", HorizontalOffset: 100, VerticalOffset: 20), Primary, Left));

    [Fact]
    public void Offsets_cannot_push_the_window_off_the_monitor()
    {
        Assert.Equal(1460, Place(new(HorizontalOffset: 2000), Primary).X);
        Assert.Equal(0, Place(new(HorizontalOffset: -2000), Primary).X);
        var low = Primary with { Bounds = new PixelRect(0, 0, 1920, 300) };
        Assert.Equal(100, Place(new(VerticalOffset: 200), low).Y);
    }

    [Fact]
    public void Notch_mode_stays_on_the_top_edge() =>
        Assert.Equal(0, Place(new(Mode: IslandMode.Notch, VerticalOffset: 50), Primary).Y);

    [Fact]
    public void A_missing_monitor_falls_back_to_the_primary_and_keeps_the_preference()
    {
        var settings = new IslandSettings(MonitorId: "gone");
        Assert.Equal(730, Place(settings, Left, Primary).X);
        Assert.Equal("gone", settings.MonitorId);
    }

    [Fact]
    public void With_no_displays_the_last_result_is_kept()
    {
        Assert.Equal(new PixelRect(0, 0, 460, 200), Place(new()));
        var placed = Place(new(), Primary);
        Assert.Equal(placed, Place(new()));
    }
}
