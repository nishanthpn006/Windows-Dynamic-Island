namespace Island.Core.Media;

public enum PlaybackState { Stopped, Paused, Playing }

[Flags]
public enum MediaControls { None = 0, Play = 1, Pause = 2, Next = 4, Previous = 8, Seek = 16 }

public enum MediaCommand { Play, Pause, Next, Previous }

/// <summary>
/// One media session at one moment. <see cref="Position"/> was true at <see cref="PositionAt"/>.
/// Missing text is empty; missing artwork is null.
/// </summary>
public sealed record MediaSnapshot(
    string SourceId,
    string SourceName,
    string Title,
    string Artist,
    string Album,
    PlaybackState State,
    MediaControls Controls,
    TimeSpan Position,
    TimeSpan Duration,
    DateTimeOffset PositionAt,
    double Rate = 1,
    byte[]? Artwork = null)
{
    /// <summary>Changes when the track or the application changes, not on pause or seek.</summary>
    public string TrackKey => string.Join('\u001f', SourceId, Title, Artist, Album);

    public bool Can(MediaControls control) => (Controls & control) == control;

    /// <summary>Where playback is now, carried forward from the last report while playing.</summary>
    public TimeSpan PositionNow(DateTimeOffset now)
    {
        TimeSpan position = Position;
        if (State == PlaybackState.Playing && now > PositionAt)
            position += (now - PositionAt) * Rate;
        if (position < TimeSpan.Zero)
            return TimeSpan.Zero;
        return position > Duration ? Duration : position;
    }
}

/// <summary>The media the island follows, and the commands it can send. Events arrive on the UI thread.</summary>
public interface IMediaSessionService : IDisposable
{
    MediaSnapshot? Current { get; }
    void SetEnabled(bool enabled);
    event Action? Changed;
    Task SendAsync(MediaCommand command);
    Task SeekAsync(TimeSpan position);
}

/// <summary>What to know about a session when choosing which one to show.</summary>
public sealed record SessionCandidate(string Id, PlaybackState State, bool IsSystemCurrent);

public static class MediaRules
{
    /// <summary>
    /// Something playing wins over something paused. Between equals, keep the one already shown,
    /// then the one Windows calls current.
    /// </summary>
    public static int Choose(IReadOnlyList<SessionCandidate> sessions, string? shownId)
    {
        int best = -1, bestScore = -1;
        for (int i = 0; i < sessions.Count; i++)
        {
            var s = sessions[i];
            int score = (int)s.State * 4 + (s.Id == shownId ? 2 : 0) + (s.IsSystemCurrent ? 1 : 0);
            if (score > bestScore)
                (best, bestScore) = (i, score);
        }
        return best;
    }

    /// <summary>A readable name from an application user model id, for when Windows has none.</summary>
    public static string SourceName(string id)
    {
        string name = id[(id.LastIndexOf('!') + 1)..];
        name = name[(name.LastIndexOf('\\') + 1)..];
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];
        return name.Length == 0 ? "Media" : name;
    }

    public static string Time(TimeSpan time) =>
        time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
}
