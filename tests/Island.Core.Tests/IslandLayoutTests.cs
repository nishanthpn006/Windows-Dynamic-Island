using Island.Core.Layout;
using Island.Core.Settings;

namespace Island.Core.Tests;

public class IslandLayoutTests
{
    private static readonly PixelRect Window = new(672, 0, 575, 250);

    [Fact]
    public void Collapsed_and_expanded_shapes_have_the_specified_sizes()
    {
        Assert.Equal(new PillShape(200, 36, 8, 18, 18), IslandLayout.Shape(IslandMode.Pill, 0));
        Assert.Equal(new PillShape(460, 160, 8, 28, 28), IslandLayout.Shape(IslandMode.Pill, 1));
    }

    [Fact]
    public void Notch_hangs_from_the_top_edge_with_square_top_corners()
    {
        Assert.Equal(new PillShape(200, 36, 0, 0, 18), IslandLayout.Shape(IslandMode.Notch, 0));
        Assert.Equal(new PillShape(460, 160, 0, 0, 28), IslandLayout.Shape(IslandMode.Notch, 1));
    }

    [Fact]
    public void Shape_never_goes_negative_when_the_spring_undershoots()
    {
        var shape = IslandLayout.Shape(IslandMode.Pill, -0.5);
        Assert.True(shape.Height >= 0 && shape.TopRadius >= 0 && shape.BottomRadius >= 0);
    }

    [Theory]
    [InlineData(IslandMode.Pill, 1.0)]
    [InlineData(IslandMode.Pill, 1.25)]
    [InlineData(IslandMode.Pill, 1.5)]
    [InlineData(IslandMode.Pill, 2.0)]
    [InlineData(IslandMode.Notch, 1.0)]
    [InlineData(IslandMode.Notch, 1.25)]
    [InlineData(IslandMode.Notch, 1.5)]
    [InlineData(IslandMode.Notch, 2.0)]
    public void Region_is_window_relative_centred_and_contains_the_shape(IslandMode mode, double scale)
    {
        var window = new PixelRect(100, 50, (int)Math.Round(460 * scale), (int)Math.Round(200 * scale));
        var shape = IslandLayout.Shape(mode, 0);

        var region = IslandLayout.Region(shape, window, scale);

        double pillLeft = (window.Width - shape.Width * scale) / 2;
        Assert.True(region.X <= pillLeft && region.X + region.Width >= pillLeft + shape.Width * scale);
        Assert.Equal(0, region.Y);
        Assert.True(region.Height >= (shape.TopGap + shape.Height) * scale);
        Assert.InRange(Math.Abs(region.X - (window.Width - region.X - region.Width)), 0, 1);
    }

    [Fact]
    public void Contains_excludes_the_right_and_bottom_edges()
    {
        var rect = new PixelRect(10, 20, 30, 40);
        Assert.True(rect.Contains(10, 20));
        Assert.True(rect.Contains(39, 59));
        Assert.False(rect.Contains(40, 30));
        Assert.False(rect.Contains(20, 60));
    }

    [Fact]
    public void Offset_moves_a_window_region_into_screen_coordinates()
    {
        var region = IslandLayout.Region(IslandLayout.Shape(IslandMode.Pill, 0), Window, 1.25);
        Assert.True(region.Offset(Window.X, Window.Y).Contains(960, 30));
        Assert.False(region.Offset(Window.X, Window.Y).Contains(960, 500));
    }
}

public class TallTabLayoutTests
{
    [Fact]
    public void Region_covers_the_taller_tabs()
    {
        var shape = IslandLayout.Shape(IslandMode.Pill, 1, IslandLayout.TallHeight);
        Assert.Equal(IslandLayout.TallHeight, shape.Height);
        Assert.True(IslandLayout.WindowHeight >= shape.TopGap + shape.Height);
        var window = new PixelRect(0, 0, (int)IslandLayout.WindowWidth, (int)IslandLayout.WindowHeight);
        Assert.True(IslandLayout.Region(shape, window, 1).Height >= shape.TopGap + shape.Height);
    }
}
