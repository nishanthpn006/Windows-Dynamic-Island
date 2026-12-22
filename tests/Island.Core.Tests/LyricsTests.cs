using System.Net;
using Island.Core.Media;

namespace Island.Core.Tests;

public class LyricsTests
{
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    [Fact]
    public void Timed_lines_are_read_in_time_order_and_tags_are_left_out()
    {
        var lines = Lrc.Parse("[ar:Someone]\r\n[00:12.50]second\n[00:05.00][01:00.250] both\nnot timed\n[00:20]\n");
        Assert.Equal(
            [new LyricLine(S(5), "both"), new LyricLine(S(12.5), "second"), new LyricLine(S(20), ""),
                new LyricLine(S(60.25), "both")],
            lines);
        Assert.Empty(Lrc.Parse(null));
    }

    [Fact]
    public void A_positive_offset_tag_brings_the_lines_earlier() =>
        Assert.Equal(S(9.5), Lrc.Parse("[offset:500]\n[00:10.00]a")[0].At);

    [Theory]
    [InlineData(0, -1)]
    [InlineData(10, 0)]
    [InlineData(19.9, 0)]
    [InlineData(20, 1)]
    [InlineData(500, 1)]
    public void The_line_being_sung_is_the_last_one_that_has_started(double at, int expected) =>
        Assert.Equal(expected, Lrc.ActiveIndex([new(S(10), "a"), new(S(20), "b")], S(at)));

    [Fact]
    public void The_wait_for_the_next_line_follows_the_playback_rate()
    {
        LyricLine[] lines = [new(S(10), "a"), new(S(20), "b")];
        Assert.Equal(S(4), Lrc.UntilNext(lines, S(6), 1));
        Assert.Equal(S(3), Lrc.UntilNext(lines, S(14), 2));
        Assert.Null(Lrc.UntilNext(lines, S(25), 1));
        Assert.Null(Lrc.UntilNext(lines, S(6), 0));
    }

    private static LyricsRecord Record(string title, string artist, double duration, string? synced = "[00:01.00]x",
        string? plain = "x", bool instrumental = false) => new(title, artist, duration, instrumental, plain, synced);

    [Theory]
    [InlineData("Song", "Band", 200, true)]
    [InlineData("song (feat. Guest)", "The Band", 201, true)]
    [InlineData("Song - Remastered 2011", "Band", 199, true)]
    [InlineData("Song", "Band, Guest", 200, true)]
    [InlineData("Song", "Band", 230, false)]
    [InlineData("Song (Live)", "Band", 200, false)]
    [InlineData("Another Song", "Band", 200, false)]
    [InlineData("Song", "Someone Else", 200, false)]
    public void Only_the_same_recording_matches(string title, string artist, double duration, bool match) =>
        Assert.Equal(match,
            LyricsMatch.Best(new("Song", "Band", "", S(200)), [Record(title, artist, duration)]) is not null);

    [Fact]
    public void Of_the_matches_a_synced_one_is_preferred_then_the_closest_length()
    {
        var best = LyricsMatch.Best(new("Song", "Band", "", S(200)),
            [Record("Song", "Band", 200, synced: null), Record("Song", "Band", 202), Record("Song", "Band", 201)]);
        Assert.Equal(201, best!.Duration);
    }

    private sealed class Server(Func<Uri, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<Uri> Asked { get; } = [];
        public List<string> Agents { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Asked.Add(request.RequestUri!);
            Agents.Add(request.Headers.UserAgent.ToString());
            return Task.FromResult(answer(request.RequestUri!));
        }
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(body) };

    private const string Synced =
        """{"trackName":"Song","artistName":"Band","duration":200,"instrumental":false,"plainLyrics":"x","syncedLyrics":"[00:01.00]x"}""";
    private static readonly LyricsQuery Query = new("Song", "Band", "Record", TimeSpan.FromSeconds(200));
    private static CancellationToken Now => TestContext.Current.CancellationToken;
    private static string Folder() => Directory.CreateTempSubdirectory("lyrics").FullName;

    [Fact]
    public async Task A_track_is_asked_for_once_and_then_read_from_the_cache()
    {
        var server = new Server(_ => Json(Synced));
        var folder = Folder();
        using (var service = new LyricsService(folder, server))
        {
            Assert.Equal(LyricsKind.Synced, (await service.GetAsync(Query, Now)).Kind);
            await service.GetAsync(Query, Now);
        }
        using var restarted = new LyricsService(folder, server);
        var again = await restarted.GetAsync(Query, Now);

        Assert.Equal([new LyricLine(TimeSpan.FromSeconds(1), "x")], again.Lines);
        Assert.Single(server.Asked);
    }

    [Fact]
    public async Task Requests_name_the_app_and_its_homepage_but_no_email_address()
    {
        var server = new Server(_ => Json(Synced));
        using var service = new LyricsService(Folder(), server);
        await service.GetAsync(Query, Now);

        var agent = Assert.Single(server.Agents);
        Assert.Matches(@"^WindowsDynamicIsland/\S+ \(\+https://github\.com/nishanthpn006/Windows-Dynamic-Island\)$", agent);
        Assert.DoesNotContain("@", agent);
    }

    [Fact]
    public async Task Search_is_tried_when_the_exact_lookup_finds_nothing()
    {
        var server = new Server(u => u.AbsolutePath == "/api/get"
            ? Json("{}", HttpStatusCode.NotFound) : Json($"[{Synced}]"));
        using var service = new LyricsService(Folder(), server);
        Assert.Equal(LyricsKind.Synced, (await service.GetAsync(Query, Now)).Kind);
        Assert.Equal(["/api/get", "/api/search"], server.Asked.Select(u => u.AbsolutePath));
    }

    [Theory]
    [InlineData("""{"trackName":"Song","artistName":"Band","duration":200,"plainLyrics":"a\nb"}""", LyricsKind.Plain)]
    [InlineData("""{"trackName":"Song","artistName":"Band","duration":200,"instrumental":true}""", LyricsKind.Instrumental)]
    public async Task Plain_and_instrumental_tracks_are_told_apart(string body, LyricsKind kind)
    {
        using var service = new LyricsService(Folder(),
            new Server(u => u.AbsolutePath == "/api/get" ? Json(body) : Json("[]")));
        Assert.Equal(kind, (await service.GetAsync(Query, Now)).Kind);
    }

    [Fact]
    public async Task Nothing_found_is_remembered_for_a_day()
    {
        var now = DateTimeOffset.UnixEpoch;
        var server = new Server(u => u.AbsolutePath == "/api/get" ? Json("{}", HttpStatusCode.NotFound) : Json("[]"));
        using var service = new LyricsService(Folder(), server, () => now);
        Assert.Equal(LyricsKind.Unavailable, (await service.GetAsync(Query, Now)).Kind);
        await service.GetAsync(Query, Now);
        Assert.Equal(2, server.Asked.Count);
        now += TimeSpan.FromHours(25);
        await service.GetAsync(Query, Now);
        Assert.Equal(4, server.Asked.Count);
    }

    [Fact]
    public async Task A_network_failure_is_reported_and_not_remembered()
    {
        bool down = true;
        var server = new Server(_ => down ? throw new HttpRequestException("offline") : Json(Synced));
        using var service = new LyricsService(Folder(), server);
        Assert.Equal(LyricsKind.Offline, (await service.GetAsync(Query, Now)).Kind);
        down = false;
        Assert.Equal(LyricsKind.Synced, (await service.GetAsync(Query, Now)).Kind);
    }

    [Fact]
    public async Task When_told_to_wait_nothing_is_sent_until_the_wait_is_over()
    {
        var now = DateTimeOffset.UnixEpoch;
        var server = new Server(_ =>
        {
            var busy = Json("{}", HttpStatusCode.TooManyRequests);
            busy.Headers.RetryAfter = new(TimeSpan.FromSeconds(30));
            return busy;
        });
        using var service = new LyricsService(Folder(), server, () => now);
        Assert.Equal(LyricsKind.Busy, (await service.GetAsync(Query, Now)).Kind);
        await service.GetAsync(Query, Now);
        Assert.Single(server.Asked);
        now += TimeSpan.FromSeconds(31);
        await service.GetAsync(Query, Now);
        Assert.Equal(2, server.Asked.Count);
    }

    [Fact]
    public async Task A_skipped_track_is_abandoned_and_not_remembered()
    {
        var server = new Server(_ => Json(Synced));
        using var service = new LyricsService(Folder(), server);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.GetAsync(Query, new CancellationToken(true)));
        Assert.Equal(LyricsKind.Synced, (await service.GetAsync(Query, Now)).Kind);
    }

    [Fact]
    public async Task Clearing_the_cache_makes_the_track_be_asked_for_again()
    {
        var server = new Server(_ => Json(Synced));
        using var service = new LyricsService(Folder(), server);
        await service.GetAsync(Query, Now);
        service.Clear();
        await service.GetAsync(Query, Now);
        Assert.Equal(2, server.Asked.Count);
    }

    [Fact]
    public async Task A_track_without_a_title_or_artist_is_never_sent()
    {
        var server = new Server(_ => Json(Synced));
        using var service = new LyricsService(Folder(), server);
        Assert.Equal(LyricsKind.Unavailable, (await service.GetAsync(Query with { Artist = "" }, Now)).Kind);
        Assert.Empty(server.Asked);
    }
}
