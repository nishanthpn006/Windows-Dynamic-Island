using System.Security.Cryptography;
using System.Text;

namespace Island.Core.Links;

/// <summary>
/// The icons of pinned sites. Each is asked for from that site only, without cookies and without the
/// page's address, and kept on disk so it is asked for once.
/// </summary>
public sealed class SiteIcons(string directory, HttpMessageHandler? handler = null) : IDisposable
{
    public const int MaxBytes = 256 * 1024;

    private static readonly string[] Places = ["/apple-touch-icon.png", "/favicon.ico"];

    private readonly HttpClient _http = new(handler ?? new HttpClientHandler { UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(5),
        MaxResponseContentBufferSize = MaxBytes,
    };
    private readonly string _folder = Path.Combine(directory, "icons");
    private readonly HashSet<string> _without = [];

    /// <returns>The file holding the icon, or null when the site has none that can be shown.</returns>
    public async Task<string?> GetAsync(PinnedSite site, CancellationToken token = default)
    {
        string file = FileFor(site);
        if (File.Exists(file))
            return file;
        var origin = new Uri(new Uri(site.Url).GetLeftPart(UriPartial.Authority));
        if (_without.Contains(origin.Host))
            return null;

        foreach (string place in Places)
        {
            try
            {
                byte[] bytes = await _http.GetByteArrayAsync(new Uri(origin, place), token);
                if (!IsPicture(bytes))
                    continue;
                Directory.CreateDirectory(_folder);
                await File.WriteAllBytesAsync(file, bytes, token);
                return file;
            }
            catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException
                || (e is TaskCanceledException && !token.IsCancellationRequested))
            {
                // Missing, too large or unreachable: try the next place.
            }
        }
        _without.Add(origin.Host);
        return null;
    }

    public void Forget(PinnedSite site)
    {
        try
        {
            File.Delete(FileFor(site));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private string FileFor(PinnedSite site) => Path.Combine(_folder,
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(new Uri(site.Url).Authority)))[..24] + ".img");

    // PNG, ICO, JPEG or GIF. Sites often answer a missing icon with a page.
    private static bool IsPicture(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) || bytes.StartsWith((ReadOnlySpan<byte>)[0, 0, 1, 0])
        || bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) || bytes.StartsWith("GIF8"u8);

    public void Dispose() => _http.Dispose();
}
