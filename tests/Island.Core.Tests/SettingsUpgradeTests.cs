using Island.Core.Clipboard;
using Island.Core.Controls;
using Island.Core.Layout;
using Island.Core.Links;
using Island.Core.Notifications;
using Island.Core.Settings;

namespace Island.Core.Tests;

public class SettingsUpgradeTests
{
    private static string Folder() => Directory.CreateTempSubdirectory("settings").FullName;

    [Fact]
    public void A_file_from_before_the_upgrade_keeps_its_values_and_gets_the_defaults()
    {
        var folder = Folder();
        File.WriteAllText(Path.Combine(folder, "settings.json"),
            """{"Version":1,"Theme":"Graphite","LeaveDelayMilliseconds":900,"HiddenShortcuts":["airplane"]}""");
        var loaded = new SettingsStore(folder).Load();

        Assert.Equal(IslandTheme.Graphite, loaded.Theme);
        Assert.Equal(900, loaded.LeaveDelayMilliseconds);
        Assert.Equal(["airplane"], loaded.HiddenShortcuts);
        Assert.True(loaded.HoverToOpen);
        Assert.Equal((100, 100, 28, 100, 100), (loaded.HoverPercent, loaded.SizePercent, loaded.CornerRadius,
            loaded.AnimationSpeedPercent, loaded.OpacityPercent));
        Assert.True(loaded.LyricsEnabled && loaded.LyricsPreferSynced && loaded.LyricsAutoScroll
            && loaded.ShowArtwork && loaded.ShowPlaybackControls && loaded.ShowProgress && loaded.CommunicationEnabled);
        Assert.Equal(("I", 8), (loaded.HotkeyLetter, loaded.MaxPinnedSites));
    }

    [Fact]
    public void Out_of_range_and_nonsense_values_are_brought_back_into_range()
    {
        var folder = Folder();
        var store = new SettingsStore(folder);
        store.Save(new IslandSettings(LeaveDelayMilliseconds: -5)
        {
            HoverPercent = 900, SizePercent = 10, CornerRadius = 90, AnimationSpeedPercent = 0, OpacityPercent = 0,
            HotkeyLetter = "7!", MaxPinnedSites = 99,
        });
        var s = store.Load();
        Assert.Equal((0, 200, 80, 36, 50, 60), (s.LeaveDelayMilliseconds, s.HoverPercent, s.SizePercent,
            s.CornerRadius, s.AnimationSpeedPercent, s.OpacityPercent));
        Assert.Equal(("I", 8), (s.HotkeyLetter, s.MaxPinnedSites));
    }

    [Fact]
    public void The_island_is_drawn_and_clickable_at_the_chosen_size()
    {
        var window = new PixelRect(0, 0, 592, 338);
        var shape = IslandLayout.Shape(IslandMode.Pill, 1, 196);
        var normal = IslandLayout.Region(shape, window, 1);
        var bigger = IslandLayout.Region(shape, window, 1, 1.2);
        Assert.Equal(460 * 1.2 + 2 * IslandLayout.Slack, bigger.Width, 1.0);
        Assert.True(bigger.Height > normal.Height);
        Assert.True(IslandLayout.WindowWidth >= 460 * 1.2 + 2 * IslandLayout.Slack);
        Assert.True(IslandLayout.WindowHeight >= IslandLayout.TopGap + IslandLayout.TallHeight * 1.2 + IslandLayout.Slack);
    }

    [Fact]
    public void The_corner_radius_applies_to_the_open_island()
    {
        Assert.Equal(12, IslandLayout.Shape(IslandMode.Pill, 1, 196, 12).BottomRadius);
        Assert.Equal(0, IslandLayout.Shape(IslandMode.Notch, 1, 196, 12).TopRadius);
    }

    [Theory]
    [InlineData(100, 216, 52)]
    [InlineData(50, 108, 26)]
    [InlineData(200, 432, 104)]
    public void The_place_to_point_at_grows_and_shrinks_around_the_top_centre(int percent, int width, int height)
    {
        var window = new PixelRect(0, 0, 592, 338);
        var area = IslandLayout.HoverArea(IslandMode.Pill, window, 1, percent);
        Assert.Equal((width, height, 0), (area.Width, area.Height, area.Y));
        Assert.Equal(296, area.X + area.Width / 2.0, 1.0);
    }

    [Fact]
    public void Controls_follow_the_chosen_order_with_the_hidden_ones_left_out()
    {
        Assert.Equal(["wifi", "bluetooth", "nightlight", "dnd", "mute", "battery", "airplane", "settings", "taskmanager"],
            Shortcuts.Arrange(null, null));
        Assert.Equal(["mute", "wifi", "bluetooth", "nightlight", "dnd", "airplane", "settings", "taskmanager"],
            Shortcuts.Arrange(["mute", "nonsense", "mute"], ["battery"]));
    }

    [Theory]
    [InlineData("Spotify", false)]
    [InlineData("spotify", false)]
    [InlineData("WhatsApp", false)]
    [InlineData("Calendar", true)]
    public void Excluded_apps_and_switched_off_messaging_are_not_shown(string app, bool shown) =>
        Assert.Equal(shown, NotificationRules.Allows(app,
            new IslandSettings { NotificationExcludedApps = [" Spotify "], CommunicationEnabled = false }));

    [Fact]
    public void Copies_made_in_an_excluded_program_are_not_remembered()
    {
        var settings = new IslandSettings { ClipboardExcludedApps = ["keepass.exe", "Signal"] };
        ClipboardCapture From(string? app) => new("text", null, [], null, app);
        Assert.Null(ClipboardRules.Accept(From("KeePass"), settings));
        Assert.Null(ClipboardRules.Accept(From("signal"), settings));
        Assert.Equal(ClipboardKind.Text, ClipboardRules.Accept(From("notepad"), settings));
        Assert.Equal(ClipboardKind.Text, ClipboardRules.Accept(From(null), settings));
    }

    [Fact]
    public void The_number_of_pinned_sites_can_be_limited_without_losing_any()
    {
        var pins = new Pins(Folder());
        Assert.True(pins.AddSite("a.com"));
        Assert.True(pins.AddSite("b.com"));
        pins.SiteLimit = 1;
        Assert.False(pins.AddSite("c.com"));
        Assert.Equal(2, pins.Sites.Count);
    }
}
