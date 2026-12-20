using System.Globalization;
using System.Net;
using System.Text.Json;
using Island.Core.Storage;

namespace Island.Core.Weather;

/// <summary>
/// Current weather from Open-Meteo (CC BY 4.0, non-commercial use). Asked only when someone calls,
/// and no more often than the interval. The last answer is kept on disk. One caller at a time.
/// </summary>
public sealed class WeatherService(HttpClient http, string cacheFile, Func<DateTimeOffset>? clock = null)
{
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RetryAfterLimit = TimeSpan.FromHours(1);
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly Func<DateTimeOffset> _now = clock ?? (() => DateTimeOffset.Now);
    private Cached? _cached;
    private bool _loaded;
    private DateTimeOffset _notBefore;
    private (double, double) _failedFor;

    private sealed record Cached(double Latitude, double Longitude, double Celsius, int Code, DateTimeOffset FetchedAt);

    /// <summary>The last attempt did not work.</summary>
    public bool Failed { get; private set; }

    public WeatherReport? Report(Place place)
    {
        Load();
        return _cached is { } c && c.Latitude == place.Latitude && c.Longitude == place.Longitude
            ? new(c.Celsius, c.Code, c.FetchedAt)
            : null;
    }

    /// <summary>Older than two intervals: at least one refresh has not happened.</summary>
    public bool IsStale(WeatherReport report, TimeSpan interval)
    {
        var age = _now() - report.FetchedAt;
        return age > 2 * interval || age < TimeSpan.Zero; // negative: the clock was put back
    }

    public async Task Refresh(Place place, TimeSpan interval, CancellationToken token = default)
    {
        var now = _now();
        if (Report(place) is { } report && now - report.FetchedAt is var age && age >= TimeSpan.Zero && age < interval)
            return;
        if (now < _notBefore && _failedFor == (place.Latitude, place.Longitude))
            return;

        string url = string.Create(CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={place.Latitude}&longitude={place.Longitude}&current=temperature_2m,weather_code");
        var wait = RetryAfterFailure;
        try
        {
            using var response = await http.GetAsync(url, token);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                wait = response.Headers.RetryAfter?.Delta ?? RetryAfterLimit;
            response.EnsureSuccessStatusCode();

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
            var current = document.RootElement.GetProperty("current");
            _cached = new(place.Latitude, place.Longitude, current.GetProperty("temperature_2m").GetDouble(),
                current.GetProperty("weather_code").GetInt32(), now);
            (Failed, _notBefore) = (false, default);
            Save();
        }
        catch (Exception e) when (IsExpected(e, token))
        {
            (Failed, _notBefore, _failedFor) = (true, now + wait, (place.Latitude, place.Longitude));
        }
    }

    /// <summary>Places called this; empty if none, null if the question could not be asked.</summary>
    public async Task<IReadOnlyList<Place>?> Search(string city, CancellationToken token = default)
    {
        try
        {
            string url = "https://geocoding-api.open-meteo.com/v1/search?count=5&language=en&format=json&name="
                + Uri.EscapeDataString(city.Trim());
            using var document = JsonDocument.Parse(await http.GetStringAsync(url, token));
            if (!document.RootElement.TryGetProperty("results", out var results))
                return [];
            return [.. results.EnumerateArray().Select(r => new Place(
                r.GetProperty("name").GetString() ?? "",
                r.TryGetProperty("country", out var country) ? country.GetString() ?? "" : "",
                r.GetProperty("latitude").GetDouble(),
                r.GetProperty("longitude").GetDouble()))];
        }
        catch (Exception e) when (IsExpected(e, token))
        {
            return null;
        }
    }

    // A timeout shows up as a cancellation that nobody asked for.
    private static bool IsExpected(Exception e, CancellationToken token) =>
        e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException
        || (e is OperationCanceledException && !token.IsCancellationRequested);

    private void Load()
    {
        if (_loaded)
            return;
        _loaded = true;
        try
        {
            if (File.Exists(cacheFile))
                _cached = JsonSerializer.Deserialize<Cached>(File.ReadAllText(cacheFile), Json);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            _cached = null; // the next answer replaces it
        }
    }

    private void Save()
    {
        try
        {
            SafeFile.Write(cacheFile, JsonSerializer.SerializeToUtf8Bytes(_cached, Json));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Only a cache: it is asked for again after a restart.
        }
    }
}
