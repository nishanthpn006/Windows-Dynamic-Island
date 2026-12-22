using System.Net;
using System.Reflection;
using System.Text.Json;

namespace Island.Core.Media;

/// <summary>
/// Lyrics from LRCLIB, asked for once per track and kept on disk. A request sends the title, artist,
/// album and length, and nothing that identifies the user. Nothing about the track is logged.
/// </summary>
public sealed class LyricsService : IDisposable
{
    private const int MaxEntries = 200;
    private static readonly TimeSpan RetryNothingAfter = TimeSpan.FromDays(1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly string _file;
    private readonly Func<DateTimeOffset> _clock;
    private readonly object _gate = new();
    private Dictionary<string, Entry>? _cache;
    private DateTimeOffset _waitUntil;

    public LyricsService(string directory, HttpMessageHandler? handler = null, Func<DateTimeOffset>? clock = null)
    {
        _http = new(handler ?? new HttpClientHandler { UseCookies = false })
        {
            BaseAddress = new Uri("https://lrclib.net"),
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = 2 * 1024 * 1024,
        };
        if (!_http.DefaultRequestHeaders.UserAgent.TryParseAdd(UserAgent()))
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("WindowsDynamicIsland");
        _file = Path.Combine(directory, "lyrics.json");
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    // LRCLIB asks clients to name themselves: app, version and a project page (never a personal address).
    private static string UserAgent()
    {
        var version = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion?.Split('+')[0];
        return $"WindowsDynamicIsland/{(string.IsNullOrWhiteSpace(version) ? "1.0" : version)} " +
            "(+https://github.com/nishanthpn006/Windows-Dynamic-Island)";
    }

    private sealed record Entry(LyricsRecord? Record, DateTimeOffset At);

    private sealed class Wait : Exception;

    public async Task<Lyrics> GetAsync(LyricsQuery query, CancellationToken token = default)
    {
        string title = LyricsMatch.Title(query.Title);
        if (title.Length == 0 || string.IsNullOrWhiteSpace(query.Artist))
            return Lyrics.None(LyricsKind.Unavailable);
        string key = $"{title}|{query.Artist.Trim().ToLowerInvariant()}|{Math.Round(query.Duration.TotalSeconds)}";

        lock (_gate)
        {
            if (Cache().TryGetValue(key, out var kept)
                && (kept.Record is not null || _clock() - kept.At < RetryNothingAfter))
                return Read(kept.Record);
        }
        if (_clock() < _waitUntil)
            return Lyrics.None(LyricsKind.Busy);

        LyricsRecord? record;
        try
        {
            record = await FindAsync(query, token).ConfigureAwait(false);
        }
        catch (Wait)
        {
            return Lyrics.None(LyricsKind.Busy);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException
            || (e is OperationCanceledException && !token.IsCancellationRequested)) // a time-out
        {
            return Lyrics.None(LyricsKind.Offline);
        }
        Keep(key, record);
        return Read(record);
    }

    /// <summary>Forgets every track.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _cache = [];
            try
            {
                File.Delete(_file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    public void Dispose() => _http.Dispose();

    /// <summary>The exact lookup first; search when it finds nothing, or nothing with times.</summary>
    private async Task<LyricsRecord?> FindAsync(LyricsQuery query, CancellationToken token)
    {
        string names = $"track_name={Uri.EscapeDataString(query.Title)}&artist_name={Uri.EscapeDataString(query.Artist)}";
        string exact = "/api/get?" + names;
        if (query.Album.Length > 0)
            exact += "&album_name=" + Uri.EscapeDataString(query.Album);
        if (query.Duration.TotalSeconds is >= 1 and <= 3600)
            exact += "&duration=" + (int)Math.Round(query.Duration.TotalSeconds);

        var first = await AskAsync<LyricsRecord>(exact, token).ConfigureAwait(false);
        if (first is not null)
            first = LyricsMatch.Best(query, [first]);
        if (first is { Instrumental: true } || !string.IsNullOrWhiteSpace(first?.SyncedLyrics))
            return first;

        var others = await AskAsync<LyricsRecord[]>("/api/search?" + names, token).ConfigureAwait(false) ?? [];
        return LyricsMatch.Best(query, first is null ? others : [first, .. others]);
    }

    private async Task<T?> AskAsync<T>(string path, CancellationToken token) where T : class
    {
        using var answer = await _http.GetAsync(path, token).ConfigureAwait(false);
        if (answer.StatusCode == HttpStatusCode.NotFound)
            return null;
        if (answer.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
        {
            var after = answer.Headers.RetryAfter?.Delta ?? TimeSpan.FromMinutes(1);
            _waitUntil = _clock() + after;
            throw new Wait();
        }
        answer.EnsureSuccessStatusCode();
        return JsonSerializer.Deserialize<T>(await answer.Content.ReadAsStringAsync(token).ConfigureAwait(false), Json);
    }

    private static Lyrics Read(LyricsRecord? record)
    {
        if (record is null)
            return Lyrics.None(LyricsKind.Unavailable);
        if (record.Instrumental)
            return Lyrics.None(LyricsKind.Instrumental);
        var timed = Lrc.Parse(record.SyncedLyrics);
        if (timed.Count > 0)
            return new(LyricsKind.Synced, timed);
        return string.IsNullOrWhiteSpace(record.PlainLyrics)
            ? Lyrics.None(LyricsKind.Unavailable)
            : new(LyricsKind.Plain,
                [.. record.PlainLyrics.Trim().Split('\n').Select(l => new LyricLine(TimeSpan.Zero, l.TrimEnd()))]);
    }

    /// <summary>Call only while holding the gate. A damaged file counts as empty.</summary>
    private Dictionary<string, Entry> Cache()
    {
        if (_cache is not null)
            return _cache;
        try
        {
            if (File.Exists(_file))
                _cache = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(_file), Json);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
        }
        return _cache ??= [];
    }

    private void Keep(string key, LyricsRecord? record)
    {
        lock (_gate)
        {
            var cache = Cache();
            cache[key] = new(record, _clock());
            foreach (var old in cache.OrderByDescending(p => p.Value.At).Skip(MaxEntries).Select(p => p.Key).ToList())
                cache.Remove(old);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                File.WriteAllText(_file, JsonSerializer.Serialize(cache, Json));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Still kept in memory for this run.
            }
        }
    }
}
