using System.Net;
using Island.Core.Links;

namespace Island.Core.Tests;

public sealed class SiteIconTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private readonly string _folder = Directory.CreateTempSubdirectory("island-icons").FullName;
    private readonly List<string> _asked = [];
    private readonly Dictionary<string, byte[]> _served = [];

    private sealed class Handler(SiteIconTests test) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            string url = request.RequestUri!.AbsoluteUri;
            test._asked.Add(url);
            return Task.FromResult(test._served.TryGetValue(url, out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private SiteIcons Icons() => new(_folder, new Handler(this));
    private static PinnedSite Site(string address = "example.com/some/page?q=secret") => PinnedSite.From(address)!;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("youtube.com", "Youtube")]
    [InlineData("https://open.spotify.com/x", "Spotify")]
    [InlineData("www.bbc.co.uk", "Bbc")]
    [InlineData("localhost:3000", "Localhost")]
    [InlineData("192.168.1.10", "192.168.1.10")]
    public void A_title_is_taken_from_the_address(string address, string title) =>
        Assert.Equal(title, PinnedSite.From(address)!.Title);

    [Fact]
    public async Task The_icon_comes_from_the_site_itself_and_is_kept()
    {
        _served["https://example.com/favicon.ico"] = Png;

        string? file = await Icons().GetAsync(Site(), TestContext.Current.CancellationToken);
        Assert.Equal(Png, await File.ReadAllBytesAsync(file!, TestContext.Current.CancellationToken));
        Assert.Equal(["https://example.com/apple-touch-icon.png", "https://example.com/favicon.ico"], _asked);

        _asked.Clear();
        Assert.Equal(file, await Icons().GetAsync(Site(), TestContext.Current.CancellationToken));
        Assert.Empty(_asked);
    }

    [Fact]
    public async Task A_page_served_in_place_of_an_icon_is_not_kept()
    {
        _served["https://example.com/apple-touch-icon.png"] = "<!doctype html>"u8.ToArray();
        _served["https://example.com/favicon.ico"] = new byte[SiteIcons.MaxBytes + 1];
        var icons = Icons();

        Assert.Null(await icons.GetAsync(Site(), TestContext.Current.CancellationToken));
        _asked.Clear();
        Assert.Null(await icons.GetAsync(Site(), TestContext.Current.CancellationToken));
        Assert.Empty(_asked); // not asked again until the next run
    }

    [Fact]
    public async Task Forgetting_a_site_deletes_its_icon()
    {
        _served["https://example.com/favicon.ico"] = Png;
        var icons = Icons();
        string file = (await icons.GetAsync(Site(), TestContext.Current.CancellationToken))!;

        icons.Forget(Site());
        Assert.False(File.Exists(file));
    }
}
