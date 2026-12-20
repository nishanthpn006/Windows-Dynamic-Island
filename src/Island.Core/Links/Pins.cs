using System.Text.Json;
using Island.Core.Storage;

namespace Island.Core.Links;

/// <summary>A web address the user pinned. It opens in the default browser.</summary>
public sealed record PinnedSite(string Name, string Url)
{
    /// <summary>A short name for a card: "youtube.com" is "Youtube".</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Title
    {
        get
        {
            if (System.Net.IPAddress.TryParse(Name.Trim('[', ']'), out _))
                return Name;
            var parts = Name.Split('.', StringSplitOptions.RemoveEmptyEntries);
            int n = Math.Max(0, parts.Length - 2);
            // "bbc.co.uk": the part before a two-part ending.
            if (n > 0 && parts[^1].Length == 2 && parts[n] is "co" or "com" or "org" or "net" or "ac" or "gov")
                n--;
            return parts.Length == 0 ? Name : char.ToUpperInvariant(parts[n][0]) + parts[n][1..];
        }
    }

    /// <summary>Null unless this is a web address: http or https, with a host and no password in it.</summary>
    public static PinnedSite? From(string? typed)
    {
        string text = (typed ?? "").Trim();
        if (text.Length == 0 || text.Any(char.IsWhiteSpace) || text.Contains('\\'))
            return null;
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || uri.UserInfo.Length > 0
            || (!uri.Host.Contains('.') && uri.Host != "localhost"))
            return null;
        string name = uri.Host.StartsWith("www.", StringComparison.Ordinal) ? uri.Host[4..] : uri.Host;
        return new(name, uri.AbsoluteUri);
    }
}

/// <summary>A program the user put in a launch slot.</summary>
public sealed record AppSlot(string Name, string Path)
{
    /// <summary>Null unless this is the full path of a program or of a shortcut to one.</summary>
    public static AppSlot? From(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !System.IO.Path.IsPathFullyQualified(path))
            return null;
        string extension = System.IO.Path.GetExtension(path);
        if (!extension.Equals(".exe", StringComparison.OrdinalIgnoreCase)
            && !extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
            return null;
        return new(System.IO.Path.GetFileNameWithoutExtension(path), path);
    }
}

/// <summary>Keeps the pinned sites and app slots in pins.json.</summary>
public sealed class Pins
{
    public const int MaxSites = 8, MaxApps = 6;

    private readonly string _file;
    private readonly List<PinnedSite> _sites = [];
    private readonly List<AppSlot> _apps = [];
    private bool _unread; // there is a file that could not be read, so it must not be written over

    private sealed record Saved(List<PinnedSite>? Sites, List<AppSlot>? Apps);

    public Pins(string directory)
    {
        _file = System.IO.Path.Combine(directory, "pins.json");
        Load();
    }

    public IReadOnlyList<PinnedSite> Sites => _sites;

    /// <summary>How many sites may be pinned. Those already there stay when it is lowered.</summary>
    public int SiteLimit { get; set; } = MaxSites;
    public IReadOnlyList<AppSlot> Apps => _apps;

    /// <summary>The last change is shown but could not be written.</summary>
    public bool SaveFailed { get; private set; }

    public bool AddSite(string typed)
    {
        if (PinnedSite.From(typed) is not { } site || _sites.Count >= SiteLimit || _sites.Any(s => s.Url == site.Url))
            return false;
        _sites.Add(site);
        Save();
        return true;
    }

    public void RemoveSite(string url)
    {
        if (_sites.RemoveAll(s => s.Url == url) > 0)
            Save();
    }

    public bool AddApp(string path)
    {
        if (AppSlot.From(path) is not { } app || _apps.Count >= MaxApps
            || _apps.Any(a => a.Path.Equals(app.Path, StringComparison.OrdinalIgnoreCase)))
            return false;
        _apps.Add(app);
        Save();
        return true;
    }

    public void RemoveApp(string path)
    {
        if (_apps.RemoveAll(a => a.Path.Equals(path, StringComparison.OrdinalIgnoreCase)) > 0)
            Save();
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_file))
                return;
            var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllBytes(_file));
            // Each entry is checked again, so an edited file cannot open anything an input box would refuse.
            _sites.AddRange((saved?.Sites ?? []).Select(s => PinnedSite.From(s?.Url)).OfType<PinnedSite>().Take(MaxSites));
            _apps.AddRange((saved?.Apps ?? []).Select(a => AppSlot.From(a?.Path)).OfType<AppSlot>().Take(MaxApps));
        }
        catch (JsonException)
        {
            SafeFile.SetAside(_file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _unread = true;
        }
    }

    private void Save()
    {
        try
        {
            if (_unread)
            {
                SafeFile.SetAside(_file);
                if (File.Exists(_file))
                    throw new IOException("The unreadable pins file could not be moved aside.");
                _unread = false;
            }
            SafeFile.Write(_file, JsonSerializer.SerializeToUtf8Bytes(new Saved(_sites, _apps)));
            SaveFailed = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            SaveFailed = true;
        }
    }
}
