using Island.Core.Settings;
using Island.Core.Shelf;
using Microsoft.Extensions.Logging;

namespace Island.App.Island;

/// <summary>Joins the shelf and its file. Create and use on the UI thread. Paths are never logged.</summary>
internal sealed class ShelfFeature
{
    private readonly ILogger _logger;
    private readonly ShelfStore _store;
    private IslandSettings _settings = new();

    public ShelfFeature(string data, ILogger logger)
    {
        _logger = logger;
        _store = new ShelfStore(data);
        Shelf.Load(_store.Load());
        Shelf.Changed += Save;
    }

    public FileShelf Shelf { get; } = new(TimeProvider.System);

    public bool Thumbnails => _settings.ShelfThumbnails;

    /// <summary>Thumbnail choice or contents changed by the settings.</summary>
    public event Action? SettingsChanged;

    /// <summary>The last write to disk failed.</summary>
    public bool SaveFailed { get; private set; }

    public void Apply(IslandSettings settings)
    {
        bool persisted = _settings.ShelfPersist;
        bool thumbnails = _settings.ShelfThumbnails;
        _settings = settings;
        if (persisted != settings.ShelfPersist)
            Save();
        if (thumbnails != settings.ShelfThumbnails)
            SettingsChanged?.Invoke();
    }

    private void Save()
    {
        try
        {
            if (_settings.ShelfPersist)
                _store.Save(Shelf.Items);
            else
                _store.Erase();
            SaveFailed = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.LogError("The file shelf could not be saved: {Error}", e.GetType().Name);
            SaveFailed = true;
        }
    }
}
