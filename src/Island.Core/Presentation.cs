using Island.Core.Media;
using Island.Core.Notifications;
using Island.Core.Settings;

namespace Island.Core;

public enum IslandContent { Idle, Media, Notification }

/// <summary>What the island has to show. A notification covers media, which returns when it goes.</summary>
public static class Presentation
{
    public static bool ShowsMedia(MediaSnapshot? media, IslandSettings settings) =>
        settings.MediaEnabled && media is not null
        && (media.State == PlaybackState.Playing
            || settings.MediaDisplay == MediaDisplay.PlayingAndPaused && media.State == PlaybackState.Paused);

    public static IslandContent Choose(
        NotificationItem? notification, MediaSnapshot? media, IslandSettings settings) =>
        notification is not null && settings.NotificationsEnabled ? IslandContent.Notification
        : ShowsMedia(media, settings) ? IslandContent.Media
        : IslandContent.Idle;
}
