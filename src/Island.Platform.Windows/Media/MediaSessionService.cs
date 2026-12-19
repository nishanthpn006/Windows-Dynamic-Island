using Island.Core.Media;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Windows.ApplicationModel;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace Island.Platform.Windows.Media;

/// <summary>
/// Follows Windows media sessions through events only. Everything, including <see cref="Changed"/>,
/// happens on the thread that owns the queue. Titles and artists are never logged.
/// </summary>
public sealed class MediaSessionService(DispatcherQueue queue, ILogger logger) : IMediaSessionService
{
    private const uint MaxArtworkBytes = 4 * 1024 * 1024;

    private readonly List<Session> _sessions = [];
    private readonly Dictionary<string, string> _names = [];
    private Manager? _manager;
    private Session? _shown;
    private bool _enabled, _refreshing, _again, _disposed;
    private DispatcherQueueTimer? _recheck;
    private string? _pendingKey, _settledKey;
    private int _failures;

    public MediaSnapshot? Current { get; private set; }
    public event Action? Changed;

    /// <summary>Off means no subscriptions at all, not just nothing shown.</summary>
    public async void SetEnabled(bool enabled)
    {
        if (_disposed || enabled == _enabled)
            return;
        _enabled = enabled;
        if (!enabled)
        {
            Detach();
            Publish(null);
            return;
        }

        try
        {
            var manager = await Manager.RequestAsync();
            // It may have been switched off, or off and on again, while Windows answered.
            if (!_enabled || _disposed || _manager is not null)
                return;
            _manager = manager;
            manager.SessionsChanged += OnSessionsChanged;
            manager.CurrentSessionChanged += OnCurrentChanged;
            Subscribe();
            Refresh();
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Media sessions are not available");
        }
    }

    private void Detach()
    {
        Unsubscribe();
        _recheck?.Stop();
        if (_manager is not null)
        {
            _manager.SessionsChanged -= OnSessionsChanged;
            _manager.CurrentSessionChanged -= OnCurrentChanged;
        }
        _manager = null;
        _shown = null;
    }

    public Task SendAsync(MediaCommand command) => TryAsync(command.ToString(), async session => command switch
    {
        MediaCommand.Play => await session.TryPlayAsync(),
        MediaCommand.Pause => await session.TryPauseAsync(),
        MediaCommand.Next => await session.TrySkipNextAsync(),
        MediaCommand.Previous => await session.TrySkipPreviousAsync(),
        _ => false,
    });

    public Task SeekAsync(TimeSpan position) => TryAsync("Seek", async session =>
    {
        // The island counts from the start of the track; Windows counts from the timeline's origin.
        var start = session.GetTimelineProperties().StartTime;
        return await session.TryChangePlaybackPositionAsync((start + position).Ticks);
    });

    private async Task TryAsync(string what, Func<Session, Task<bool>> command)
    {
        if (_shown is not { } session)
            return;
        try
        {
            bool accepted = await command(session);
            logger.LogInformation("media command {Command} accepted={Accepted}", what, accepted);
        }
        catch (Exception e)
        {
            // The application may have closed between the click and the call.
            logger.LogWarning(e, "Media command {Command} failed", what);
        }
        Refresh();
    }

    private void OnSessionsChanged(Manager sender, SessionsChangedEventArgs args) => queue.TryEnqueue(() =>
    {
        if (_disposed)
            return;
        Subscribe();
        Refresh();
    });

    private void OnCurrentChanged(Manager sender, CurrentSessionChangedEventArgs args) => Post();
    private void OnProperties(Session sender, MediaPropertiesChangedEventArgs args) => Post();
    private void OnPlayback(Session sender, PlaybackInfoChangedEventArgs args) => Post();
    private void OnTimeline(Session sender, TimelinePropertiesChangedEventArgs args) => Post();
    private void Post() => queue.TryEnqueue(Refresh);

    /// <summary>Drops every old subscription before adding new ones, so none can double up.</summary>
    private void Subscribe()
    {
        Unsubscribe();
        if (_manager is null)
            return;
        try
        {
            foreach (var session in _manager.GetSessions())
            {
                session.MediaPropertiesChanged += OnProperties;
                session.PlaybackInfoChanged += OnPlayback;
                session.TimelinePropertiesChanged += OnTimeline;
                _sessions.Add(session);
            }
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Media sessions could not be listed");
        }
    }

    private void Unsubscribe()
    {
        foreach (var session in _sessions)
        {
            try
            {
                session.MediaPropertiesChanged -= OnProperties;
                session.PlaybackInfoChanged -= OnPlayback;
                session.TimelinePropertiesChanged -= OnTimeline;
            }
            catch (Exception e)
            {
                logger.LogDebug(e, "A closed media session could not be released");
            }
        }
        _sessions.Clear();
    }

    /// <summary>One read at a time; events that arrive meanwhile cause exactly one more.</summary>
    private async void Refresh()
    {
        _again = true;
        if (_refreshing || _manager is null)
            return;
        _refreshing = true;
        try
        {
            while (_again && _manager is not null)
            {
                _again = false;
                var (session, snapshot) = await ReadAsync();
                if (_manager is null)
                    break;
                if (snapshot is null && session is not null)
                {
                    // Windows can briefly refuse to answer for a new session. Keep what is shown.
                    if (++_failures <= 3)
                        Recheck();
                    continue;
                }
                _failures = 0;
                _shown = session;
                Publish(snapshot is null ? null : Settle(snapshot));
            }
        }
        finally
        {
            _refreshing = false;
        }
    }

    /// <summary>
    /// Artwork often arrives after the title, sometimes without saying so. Until one more look, the
    /// picture already shown stays, so a track change does not flash the placeholder.
    /// </summary>
    private MediaSnapshot Settle(MediaSnapshot snapshot)
    {
        if (snapshot.Artwork is not null || snapshot.TrackKey == _settledKey)
            return snapshot;
        if (snapshot.TrackKey != _pendingKey)
        {
            _pendingKey = snapshot.TrackKey;
            Recheck();
        }
        return Current?.SourceId == snapshot.SourceId ? snapshot with { Artwork = Current.Artwork } : snapshot;
    }

    /// <summary>One more read shortly; not polling, since nothing restarts it by itself.</summary>
    private void Recheck()
    {
        if (_recheck is null)
        {
            _recheck = queue.CreateTimer();
            _recheck.IsRepeating = false;
            _recheck.Interval = TimeSpan.FromMilliseconds(700);
            _recheck.Tick += (_, _) =>
            {
                _settledKey = _pendingKey;
                Refresh();
            };
        }
        _recheck.Stop();
        _recheck.Start();
    }

    private async Task<(Session?, MediaSnapshot?)> ReadAsync()
    {
        Session? failed = null;
        try
        {
            string? current = _manager?.GetCurrentSession()?.SourceAppUserModelId;
            var candidates = _sessions.Select(s => new SessionCandidate(
                s.SourceAppUserModelId, State(s.GetPlaybackInfo()), s.SourceAppUserModelId == current)).ToList();
            int chosen = MediaRules.Choose(candidates, Current?.SourceId);
            if (chosen < 0)
                return (null, null);

            var session = _sessions[chosen];
            failed = session;
            string id = session.SourceAppUserModelId;
            var properties = await session.TryGetMediaPropertiesAsync();
            var info = session.GetPlaybackInfo();
            var timeline = session.GetTimelineProperties();
            byte[]? artwork = await ReadArtworkAsync(properties?.Thumbnail);

            var snapshot = new MediaSnapshot(
                id, Name(id), properties?.Title ?? "", properties?.Artist ?? "", properties?.AlbumTitle ?? "",
                State(info), Controls(info.Controls),
                timeline.Position - timeline.StartTime, timeline.EndTime - timeline.StartTime,
                timeline.LastUpdatedTime.Year > 2000 ? timeline.LastUpdatedTime : DateTimeOffset.UtcNow,
                info.PlaybackRate ?? 1, artwork);
            return (session, snapshot);
        }
        catch (Exception e)
        {
            logger.Log(_failures < 3 ? LogLevel.Information : LogLevel.Warning, e, "A media session could not be read");
            return (failed, null);
        }
    }

    private void Publish(MediaSnapshot? snapshot)
    {
        // Keep the same array for unchanged artwork, so the view can skip decoding it again.
        if (snapshot?.Artwork is { } bytes && Current?.Artwork is { } old && bytes.AsSpan().SequenceEqual(old))
            snapshot = snapshot with { Artwork = old };
        if (snapshot == Current)
            return;

        if (snapshot?.TrackKey != Current?.TrackKey || snapshot?.State != Current?.State)
            logger.LogInformation("media source={Source} state={State} artwork={Artwork}",
                snapshot?.SourceId ?? "none", snapshot?.State, snapshot?.Artwork is not null);
        Current = snapshot;
        Changed?.Invoke();
    }

    private async Task<byte[]?> ReadArtworkAsync(IRandomAccessStreamReference? reference)
    {
        if (reference is null)
            return null;
        try
        {
            using var stream = await reference.OpenReadAsync();
            if (stream.Size == 0 || stream.Size > MaxArtworkBytes)
                return null;
            using var reader = new DataReader(stream);
            await reader.LoadAsync((uint)stream.Size);
            var bytes = new byte[stream.Size];
            reader.ReadBytes(bytes);
            return bytes;
        }
        catch (Exception e)
        {
            logger.LogDebug(e, "Artwork could not be read");
            return null;
        }
    }

    private string Name(string id)
    {
        if (_names.TryGetValue(id, out var name))
            return name;
        try
        {
            name = AppInfo.GetFromAppUserModelId(id).DisplayInfo.DisplayName;
        }
        catch (Exception)
        {
            name = null; // most desktop programs have no app entry
        }
        return _names[id] = string.IsNullOrWhiteSpace(name) ? MediaRules.SourceName(id) : name;
    }

    private static PlaybackState State(GlobalSystemMediaTransportControlsSessionPlaybackInfo info) =>
        info.PlaybackStatus switch
        {
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => PlaybackState.Playing,
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => PlaybackState.Paused,
            _ => PlaybackState.Stopped,
        };

    private static MediaControls Controls(GlobalSystemMediaTransportControlsSessionPlaybackControls c) =>
        (c.IsPlayEnabled ? MediaControls.Play : 0)
        | (c.IsPauseEnabled ? MediaControls.Pause : 0)
        | (c.IsNextEnabled ? MediaControls.Next : 0)
        | (c.IsPreviousEnabled ? MediaControls.Previous : 0)
        | (c.IsPlaybackPositionEnabled ? MediaControls.Seek : 0);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _enabled = false;
        Detach();
    }
}
