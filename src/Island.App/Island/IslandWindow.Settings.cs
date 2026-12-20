using System.Diagnostics;
using Island.Core.Links;
using Island.Core.Shelf;
using Island.Platform.Windows.Controls;
using Island.Platform.Windows.Startup;
using Microsoft.Extensions.Logging;

namespace Island.App.Island;

/// <summary>What the Settings window reads and changes besides the settings file.</summary>
public sealed partial class IslandWindow
{
    public bool StartsWithWindows => StartupEntry.IsOn;

    public bool SetStartsWithWindows(bool on) => StartupEntry.Set(on);

    public IReadOnlyList<ShelfItem> ShelfItems => _shelf.Shelf.Items;

    public void RemoveFromShelf(string path) => _shelf.Shelf.Remove(path);

    public IReadOnlyList<PinnedSite> PinnedSites => _pins.Sites;

    public IReadOnlyList<AppSlot> PinnedApps => _pins.Apps;

    public bool AddSite(string address) => Reloaded(_pins.AddSite(address));

    public bool AddApp(string path) => Reloaded(_pins.AddApp(path));

    public void RemoveSite(string url)
    {
        if (_pins.Sites.FirstOrDefault(s => s.Url == url) is { } site)
            _icons.Forget(site);
        _pins.RemoveSite(url);
        Reloaded(true);
    }

    public void RemoveApp(string path)
    {
        _pins.RemoveApp(path);
        Reloaded(true);
    }

    public void ClearPins()
    {
        foreach (var site in _pins.Sites.ToList())
            RemoveSite(site.Url);
        foreach (var app in _pins.Apps.ToList())
            RemoveApp(app.Path);
    }

    public void ClearLyrics() => _words.Clear();

    public void ClearNotifications() => _notifications.Clear();

    /// <summary>Everything that can be fetched again.</summary>
    public void ClearCaches()
    {
        _words.Clear();
        foreach (var site in _pins.Sites)
            _icons.Forget(site);
        try
        {
            File.Delete(Path.Combine(_data, "weather.json"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(e, "The weather cache could not be deleted");
        }
        Reloaded(true);
    }

    public void OpenDataFolder(bool logs)
    {
        string folder = logs ? Path.Combine(_data, "logs") : _data;
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            _logger.LogWarning(e, "The folder could not be opened");
        }
    }

    public IReadOnlyList<AudioDevice> AudioDevices(bool microphone) => (microphone ? _microphone : _audio).Devices();

    public bool UseAudioDevice(bool microphone, string id) => (microphone ? _microphone : _audio).Use(id);

    private bool Reloaded(bool changed)
    {
        Body.Websites.Reload();
        Body.Launcher.Reload();
        return changed;
    }
}
