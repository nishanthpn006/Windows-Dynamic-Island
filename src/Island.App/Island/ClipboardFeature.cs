using Island.Core.Clipboard;
using Island.Core.Settings;
using Island.Platform.Windows.Clipboard;
using Island.Platform.Windows.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;

namespace Island.App.Island;

/// <summary>Joins the Windows clipboard, the history and its files. Create and use on the UI thread.</summary>
internal sealed class ClipboardFeature : IDisposable
{
    private readonly ILogger _logger;
    private readonly WindowsClipboard _source;
    private readonly ClipboardStore _store;
    private Task _writing;
    private IslandSettings _settings = new();
    private readonly DispatcherQueue _queue;
    private bool _loaded, _disposed, _cleared;

    public ClipboardFeature(string data, ILogger logger, DispatcherQueue queue)
    {
        _logger = logger;
        _queue = queue;
        _source = new WindowsClipboard(logger);
        _store = new ClipboardStore(Path.Combine(data, "clipboard"), new DpapiProtector());
        _source.Copied += OnCopied;

        _writing = Task.Run(() =>
        {
            IReadOnlyList<ClipboardEntry> saved = [];
            try
            {
                saved = _store.Load();
            }
            catch (Exception e) // whatever it is, copying must still be followed
            {
                logger.LogError("Clipboard history could not be read: {Error}", e.GetType().Name);
            }
            queue.TryEnqueue(() =>
            {
                if (_disposed)
                    return;
                if (!_cleared) // cleared while still being read
                    History.Load(saved);
                History.Changed += Save;
                _loaded = true;
                Apply(_settings);
                Loaded?.Invoke();
            });
        });
    }

    public ClipboardHistory History { get; } = new(TimeProvider.System);

    /// <summary>The saved history has arrived.</summary>
    public event Action? Loaded;

    /// <summary>The last write to disk failed.</summary>
    public bool SaveFailed { get; private set; }
    public event Action? SaveFailedChanged;

    public void Apply(IslandSettings settings)
    {
        _settings = settings;
        if (!_loaded)
            return; // applied again once loaded, so nothing saved is overwritten
        History.Limit = settings.ClipboardLimit;
        _source.SetEnabled(settings.ClipboardEnabled);
    }

    public Task<bool> CopyAsync(ClipboardEntry entry) => _source.SetAsync(entry);

    /// <summary>Forgets everything, on screen and on disk.</summary>
    public void Clear()
    {
        _cleared = true;
        History.Clear();
        Write(_store.Erase);
    }

    private void OnCopied(ClipboardCapture capture)
    {
        switch (ClipboardRules.Accept(capture, _settings))
        {
            case ClipboardKind.Text:
                History.AddText(capture.Text!);
                break;
            case ClipboardKind.Image:
                History.AddImage(capture.Png!);
                break;
        }
    }

    private void Save()
    {
        var entries = History.Entries.ToArray();
        Write(() => _store.Save(entries));
    }

    /// <summary>One write at a time, off the UI thread.</summary>
    private void Write(Action write) => _writing = _writing.ContinueWith(_ =>
    {
        try
        {
            write();
            Report(failed: false);
        }
        catch (Exception e)
        {
            _logger.LogError("Clipboard history could not be saved: {Error}", e.GetType().Name);
            Report(failed: true);
        }
    }, TaskScheduler.Default);

    private void Report(bool failed) => _queue.TryEnqueue(() =>
    {
        if (_disposed || failed == SaveFailed)
            return;
        SaveFailed = failed;
        SaveFailedChanged?.Invoke();
    });

    public void Dispose()
    {
        _disposed = true;
        _source.Dispose();
        _writing.Wait(TimeSpan.FromSeconds(3)); // let the last change reach the disk
    }
}
