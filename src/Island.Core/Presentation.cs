using Island.Core.Media;
using Island.Core.Settings;

namespace Island.Core;

public enum IslandContent { Idle, Media }

/// <summary>What the island has to show. Notifications are not its business: they float on their own.</summary>
public static class Presentation
{
    public static bool ShowsMedia(MediaSnapshot? media, IslandSettings settings) =>
        settings.MediaEnabled && media is not null
        && (media.State == PlaybackState.Playing
            || settings.MediaDisplay == MediaDisplay.PlayingAndPaused && media.State == PlaybackState.Paused);

    public static IslandContent Choose(MediaSnapshot? media, IslandSettings settings) =>
        ShowsMedia(media, settings) ? IslandContent.Media : IslandContent.Idle;
}
