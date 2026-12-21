using Island.Core.Media;
using Island.Core.Settings;
using Island.Core.State;

namespace Island.Core;

/// <summary>
/// Decides when the island opens by itself: for a new track, if asked to. Notifications never open it: they
/// have a floating pill of their own. Anything the user does wins, because the state machine ignores a peek then.
/// </summary>
public sealed class Coordinator(IslandController controller, IDelayScheduler mediaPeek, Func<bool> pointerInside)
{
    public static readonly TimeSpan MediaPeek = TimeSpan.FromSeconds(3);

    private string? _track;
    private bool _forMedia;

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
        if (_forMedia)
            return; // a new track opened it again meanwhile
        // The pointer may have come to rest there without an event; then it is the user's now.
        controller.Send(pointerInside() ? IslandInput.PointerEntered : IslandInput.EndPeek);
    }
}
