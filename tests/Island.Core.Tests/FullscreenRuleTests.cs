using Island.Core.Display;
using Island.Core.Layout;

namespace Island.Core.Tests;

public class FullscreenRuleTests
{
    private static readonly DisplayInfo Screen = new("A", new PixelRect(0, 0, 1920, 1080), 1.25, true);
    private static readonly WindowSnapshot Full = new(Screen.Bounds, true, false, false, false, false);

    private static bool Check(WindowSnapshot window) => FullscreenRule.IsFullscreen(window, Screen);

    [Fact]
    public void A_window_covering_the_whole_monitor_is_fullscreen()
    {
        Assert.True(Check(Full));
        Assert.True(Check(Full with { Bounds = new PixelRect(-8, -8, 1936, 1096) }));
    }

    [Fact]
    public void Covering_only_the_work_area_is_not() =>
        Assert.False(Check(Full with { Bounds = new PixelRect(0, 0, 1920, 1032) }));

    [Fact]
    public void A_maximised_window_with_a_title_bar_is_not_even_with_an_auto_hide_taskbar() =>
        Assert.False(Check(Full with { IsMaximizedWithCaption = true }));

    [Fact]
    public void The_desktop_and_shell_are_not() => Assert.False(Check(Full with { IsShellWindow = true }));

    [Fact]
    public void Own_cloaked_and_hidden_windows_are_not()
    {
        Assert.False(Check(Full with { IsOwnProcess = true }));
        Assert.False(Check(Full with { IsCloaked = true }));
        Assert.False(Check(Full with { IsVisible = false }));
    }

    [Fact]
    public void Fullscreen_on_another_monitor_is_not() =>
        Assert.False(Check(Full with { Bounds = new PixelRect(1920, 0, 2560, 1440) }));
}
