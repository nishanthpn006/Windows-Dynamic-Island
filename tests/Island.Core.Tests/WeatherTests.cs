using System.Net;
using Island.Core.Weather;

namespace Island.Core.Tests;

public sealed class WeatherTests : IDisposable
{
    private const string Good = """{"current":{"temperature_2m":28.4,"weather_code":3}}""";
    private static readonly Place Chennai = new("Chennai", "India", 13.08, 80.27);
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);

    private readonly string _directory = Directory.CreateTempSubdirectory("island-weather").FullName;
    private readonly FakeHandler _server = new();
    private DateTimeOffset _now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    private WeatherService Service() => new(new HttpClient(_server), Path.Combine(_directory, "weather.json"), () => _now);

    public void Dispose() => Directory.Delete(_directory, true);

    [Fact]
    public async Task A_good_answer_is_shown_and_cached()
    {
        _server.Body = Good;
        var service = Service();
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);

        Assert.Equal(new WeatherReport(28.4, 3, _now), service.Report(Chennai));
        Assert.False(service.Failed);
        Assert.Equal(new WeatherReport(28.4, 3, _now), Service().Report(Chennai));
        Assert.Contains("latitude=13.08&longitude=80.27", _server.Last);
    }

    [Fact]
    public async Task A_fresh_report_is_not_asked_for_again()
    {
        _server.Body = Good;
        var service = Service();
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);
        _now += TimeSpan.FromMinutes(29);
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);
        Assert.Equal(1, _server.Requests);
        _now += TimeSpan.FromMinutes(2);
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);
        Assert.Equal(2, _server.Requests);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.OK)] // offline
    [InlineData("not json", HttpStatusCode.OK)]
    [InlineData("{}", HttpStatusCode.OK)]
    [InlineData("""{"current":{"weather_code":3}}""", HttpStatusCode.OK)]
    [InlineData("oops", HttpStatusCode.InternalServerError)]
    public async Task A_failure_keeps_the_last_report(string? body, HttpStatusCode status)
    {
        _server.Body = Good;
        var service = Service();
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);
        var first = service.Report(Chennai);

        (_server.Body, _server.Status) = (body, status);
        _now += TimeSpan.FromHours(2);
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);

        Assert.Equal(first, service.Report(Chennai));
        Assert.True(service.Failed);
        Assert.True(service.IsStale(first!, Interval));
    }

    [Fact]
    public async Task Failures_are_not_retried_at_once()
    {
        _server.Body = null;
        var service = Service();
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);
        Assert.Equal(1, _server.Requests);
        _now += TimeSpan.FromMinutes(6);
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);
        Assert.Equal(2, _server.Requests);
    }

    [Fact]
    public async Task A_rate_limit_is_respected()
    {
        (_server.Status, _server.RetryAfter) = (HttpStatusCode.TooManyRequests, TimeSpan.FromHours(3));
        var service = Service();
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);
        _now += TimeSpan.FromHours(2);
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);
        Assert.Equal(1, _server.Requests);
    }

    [Fact]
    public async Task Another_place_does_not_borrow_the_report()
    {
        _server.Body = Good;
        var service = Service();
        await service.Refresh(Chennai, Interval, TestContext.Current.CancellationToken);
        var oslo = new Place("Oslo", "Norway", 59.91, 10.75);
        Assert.Null(service.Report(oslo));
        await service.Refresh(oslo, Interval, TestContext.Current.CancellationToken);
        Assert.Equal(2, _server.Requests);
    }

    [Fact]
    public void A_corrupt_cache_is_ignored()
    {
        File.WriteAllText(Path.Combine(_directory, "weather.json"), "{ nonsense");
        Assert.Null(Service().Report(Chennai));
    }

    [Fact]
    public async Task Cities_are_searched_by_name()
    {
        _server.Body = """{"results":[{"name":"Chennai","country":"India","latitude":13.08,"longitude":80.27}]}""";
        Assert.Equal([Chennai], await Service().Search("Chennai & co", TestContext.Current.CancellationToken));
        Assert.Contains("name=Chennai%20%26%20co", _server.Last);
        _server.Body = "{}";
        Assert.Empty((await Service().Search("Nowhere", TestContext.Current.CancellationToken))!);
        _server.Body = null;
        Assert.Null(await Service().Search("Chennai", TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(0, "Clear")]
    [InlineData(3, "Overcast")]
    [InlineData(63, "Rain")]
    [InlineData(75, "Snow")]
    [InlineData(95, "Thunderstorm")]
    [InlineData(1234, "Unknown")]
    public void Weather_codes_are_named(int code, string text) =>
        Assert.Equal(text, WeatherCodes.Describe(code).Text);

    [Fact]
    public void Temperature_follows_the_region()
    {
        Assert.Equal("28°C", WeatherCodes.Temperature(28.4, metric: true));
        Assert.Equal("83°F", WeatherCodes.Temperature(28.4, metric: false));
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        public string? Body;
        public HttpStatusCode Status = HttpStatusCode.OK;
        public TimeSpan? RetryAfter;
        public int Requests;
        public string Last = "";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests++;
            Last = request.RequestUri!.AbsoluteUri;
            if (Body is null && Status == HttpStatusCode.OK)
                throw new HttpRequestException("offline");
            var response = new HttpResponseMessage(Status) { Content = new StringContent(Body ?? "") };
            if (RetryAfter is { } wait)
                response.Headers.RetryAfter = new(wait);
            return Task.FromResult(response);
        }
    }
}

public sealed class WeatherClockTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("island-weather-clock").FullName;

    public void Dispose() => Directory.Delete(_directory, true);

    [Fact]
    public async Task A_report_from_the_future_is_stale_and_asked_for_again()
    {
        // The clock was put back after the report was saved.
        var now = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        File.WriteAllText(Path.Combine(_directory, "weather.json"),
            """{"Latitude":1,"Longitude":2,"Celsius":5,"Code":0,"FetchedAt":"2027-12-20T10:00:00+00:00"}""");
        var server = new CountingHandler();
        var service = new WeatherService(new HttpClient(server), Path.Combine(_directory, "weather.json"), () => now);
        var place = new Place("A", "B", 1, 2);

        Assert.True(service.IsStale(service.Report(place)!, TimeSpan.FromMinutes(30)));
        await service.Refresh(place, TimeSpan.FromMinutes(30), TestContext.Current.CancellationToken);
        Assert.Equal(1, server.Requests);
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int Requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"current":{"temperature_2m":1,"weather_code":0}}"""),
            });
        }
    }
}
