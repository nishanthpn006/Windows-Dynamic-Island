using Island.Core.Media;
using Island.Core.Notifications;
using Island.Core.Settings;
using Island.Core.State;

namespace Island.Core;

/// <summary>
/// Decides when the island opens by itself: for a new notification, or for a new track if asked to.
/// Anything the user does wins, because the state machine ignores a peek then.
/// </summary>
public sealed class Coordinator(
    IslandController controller, NotificationQueue notifications, IDelayScheduler mediaPeek, Func<bool> pointerInside)
{
    public static readonly TimeSpan MediaPeek = TimeSpan.FromSeconds(3);

    private uint? _announced;
    private string? _track;
    private bool _forNotification, _forMedia;

    public void NotificationsChanged(IslandSettings settings)
    {
        uint? id = notifications.Current?.Id;
        if (id == _announced)
            return;
        _announced = id;

        if (id is not null && settings.NotificationDisplay == NotificationDisplay.ExpandIsland)
        {
            _forNotification = true;
            controller.Send(IslandInput.Peek);
        }
        else if (id is null && _forNotification)
        {
            _forNotification = false;
            End();
        }
    }

    public void MediaChanged(MediaSnapshot? media, IslandSettings settings)
    {
        if (media?.State != PlaybackState.Playing || media.TrackKey == _track)
        {
            if (media is null)
                _track = null;
            return;
        }
        _track = media.TrackKey;
        if (!settings.MediaEnabled || !settings.MediaAutoExpand)
            return;

        _forMedia = true;
        controller.Send(IslandInput.Peek);
        mediaPeek.Start(MediaPeek, () =>
        {
            _forMedia = false;
            End();
        });
    }

    private void End()
    {
        if (_forNotification || _forMedia)
            return; // the other reason to be open still holds
        // The pointer may have come to rest there without an event; then it is the user's now.
        controller.Send(pointerInside() ? IslandInput.PointerEntered : IslandInput.EndPeek);
    }
}
