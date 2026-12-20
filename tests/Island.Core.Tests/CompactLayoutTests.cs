using Island.Core.Layout;
using Island.Core.Settings;

namespace Island.Core.Tests;

public class CompactLayoutTests
{
    [Fact]
    public void An_alert_is_a_small_pill_and_lyrics_are_a_wide_one()
    {
        var alert = IslandLayout.Shape(IslandMode.Pill, 1, IslandLayout.AlertHeight, IslandLayout.AlertHeight / 2,
            IslandLayout.AlertWidth);
        Assert.Equal((400, 64, 32), (alert.Width, alert.Height, alert.BottomRadius));
        var lyrics = IslandLayout.Shape(IslandMode.Pill, 1, IslandLayout.LyricsHeight, expandedWidth: IslandLayout.LyricsWidth);
        Assert.Equal((540, 156), (lyrics.Width, lyrics.Height));
        Assert.True(IslandLayout.WindowWidth >= IslandLayout.LyricsWidth * IslandLayout.MaxSize + 2 * IslandLayout.Slack);
    }

    [Fact]
    public void The_glass_theme_is_saved_and_the_old_ones_keep_their_values()
    {
        var folder = Directory.CreateTempSubdirectory("theme").FullName;
        new SettingsStore(folder).Save(new IslandSettings(Theme: IslandTheme.Glass));
        Assert.Equal(IslandTheme.Glass, new SettingsStore(folder).Load().Theme);
        Assert.Equal((0, 1, 2), ((int)IslandTheme.Black, (int)IslandTheme.Graphite, (int)IslandTheme.Glass));
    }
}
