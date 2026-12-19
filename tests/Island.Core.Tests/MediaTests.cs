using Island.Core.Media;
using Island.Core.Settings;

namespace Island.Core.Tests;

public class MediaTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static MediaSnapshot Track(PlaybackState state = PlaybackState.Playing, int position = 10) => new(
        "app", "App", "Title", "Artist", "Album", state, MediaControls.Play | MediaControls.Next,
        TimeSpan.FromSeconds(position), TimeSpan.FromSeconds(100), T0);

    [Fact]
    public void Position_advances_only_while_playing()
    {
        Assert.Equal(15, Track().PositionNow(T0.AddSeconds(5)).TotalSeconds);
        Assert.Equal(10, Track(PlaybackState.Paused).PositionNow(T0.AddSeconds(5)).TotalSeconds);
    }

    [Fact]
    public void Position_stays_within_the_track()
    {
        Assert.Equal(100, Track().PositionNow(T0.AddHours(1)).TotalSeconds);
        Assert.Equal(0, Track(position: -5).PositionNow(T0).TotalSeconds);
    }

    [Fact]
    public void Unsupported_controls_are_reported()
    {
        Assert.True(Track().Can(MediaControls.Next));
        Assert.False(Track().Can(MediaControls.Seek));
    }

    [Fact]
    public void Pausing_keeps_the_track_key_and_a_new_title_changes_it()
    {
        Assert.Equal(Track().TrackKey, Track(PlaybackState.Paused, 50).TrackKey);
        Assert.NotEqual(Track().TrackKey, (Track() with { Title = "Other" }).TrackKey);
    }

    [Fact]
    public void No_sessions_means_no_choice() => Assert.Equal(-1, MediaRules.Choose([], null));

    [Fact]
    public void A_playing_session_beats_the_paused_current_one() => Assert.Equal(1, MediaRules.Choose(
        [new("a", PlaybackState.Paused, true), new("b", PlaybackState.Playing, false)], "a"));

    [Fact]
    public void Between_equals_the_shown_one_is_kept_then_the_current_one()
    {
        SessionCandidate[] both = [new("a", PlaybackState.Playing, false), new("b", PlaybackState.Playing, true)];
        Assert.Equal(0, MediaRules.Choose(both, "a"));
        Assert.Equal(1, MediaRules.Choose(both, null));
    }

    [Theory]
    [InlineData("Spotify.exe", "Spotify")]
    [InlineData("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic", "Microsoft.ZuneMusic")]
    [InlineData(@"C:\apps\player.exe", "player")]
    [InlineData("", "Media")]
    public void Source_names_are_readable(string id, string expected) =>
        Assert.Equal(expected, MediaRules.SourceName(id));

    [Fact]
    public void Times_show_hours_only_when_needed()
    {
        Assert.Equal("3:05", MediaRules.Time(TimeSpan.FromSeconds(185)));
        Assert.Equal("1:00:00", MediaRules.Time(TimeSpan.FromHours(1)));
    }

    [Fact]
    public void Display_setting_decides_whether_paused_media_shows()
    {
        var paused = Track(PlaybackState.Paused);
        Assert.True(Presentation.ShowsMedia(paused, new IslandSettings()));
        Assert.False(Presentation.ShowsMedia(paused, new IslandSettings(MediaDisplay: MediaDisplay.PlayingOnly)));
        Assert.False(Presentation.ShowsMedia(Track(), new IslandSettings(MediaEnabled: false)));
        Assert.False(Presentation.ShowsMedia(Track(PlaybackState.Stopped), new IslandSettings()));
    }

    [Fact]
    public void A_notification_covers_media_and_media_returns_after_it()
    {
        var settings = new IslandSettings();
        Assert.Equal(IslandContent.Notification, Presentation.Choose(new(1, "a", "b", "c"), Track(), settings));
        Assert.Equal(IslandContent.Media, Presentation.Choose(null, Track(), settings));
        Assert.Equal(IslandContent.Idle, Presentation.Choose(null, null, settings));
    }
}
