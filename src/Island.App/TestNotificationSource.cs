using Island.Core.Notifications;
using Microsoft.UI.Dispatching;

namespace Island.App;

/// <summary>
/// Only with <c>--test-notifications</c>: takes made-up notifications from a file, so the card can be
/// checked on a real desktop without any Windows notification source. Never reads real ones.
/// Each appended line is <c>add|id|app|title|body|appid</c> or <c>remove|id</c>.
/// </summary>
internal sealed class TestNotificationSource : INotificationSource
{
    private const string FileName = "test-notifications.txt";
    private readonly FileSystemWatcher _watcher;
    private int _read;

    public TestNotificationSource(string directory, DispatcherQueue queue)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, FileName);
        _watcher = new FileSystemWatcher(directory, FileName);
        FileSystemEventHandler read = (_, _) => queue.TryEnqueue(() => Read(path));
        _watcher.Changed += read;
        _watcher.Created += read;
        _watcher.EnableRaisingEvents = true;
    }

    public NotificationAccess Access => NotificationAccess.Available;
    public void SetEnabled(bool enabled) { }
    public event Action<NotificationItem>? Arrived;
    public event Action<uint>? Removed;

    private void Read(string path)
    {
        string[] lines;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            lines = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
        catch (IOException)
        {
            return; // still being written; another change event follows
        }

        foreach (string line in lines.Skip(_read))
        {
            _read++;
            string[] parts = line.Split('|');
            if (parts.Length < 2 || !uint.TryParse(parts[1], out uint id))
                continue;
            if (parts[0] == "remove")
                Removed?.Invoke(id);
            else
                Arrived?.Invoke(new(id, Part(2), Part(3), Part(4), AppId: Part(5)));

            string Part(int i) => i < parts.Length ? parts[i] : "";
        }
    }

    public void Dispose() => _watcher.Dispose();
}
