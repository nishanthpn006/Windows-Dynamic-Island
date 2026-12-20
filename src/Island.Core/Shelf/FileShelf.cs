namespace Island.Core.Shelf;

/// <summary>A reference to a file. The file itself is never copied, moved or changed.</summary>
public sealed record ShelfItem(string Path, DateTimeOffset AddedAt);

/// <summary>Files the user has set aside, in the order added.</summary>
public sealed class FileShelf(TimeProvider time)
{
    public const int MaxItems = 100;

    private readonly List<ShelfItem> _items = [];

    public IReadOnlyList<ShelfItem> Items => _items;
    public event Action? Changed;

    public void Load(IEnumerable<ShelfItem> items) => _items.AddRange(items.Take(MaxItems - _items.Count));

    /// <summary>Returns how many were new. Folders and repeats are left out.</summary>
    public int Add(IEnumerable<string> paths)
    {
        int added = 0;
        foreach (string path in paths)
        {
            if (_items.Count >= MaxItems || string.IsNullOrWhiteSpace(path) || Find(path) >= 0 || Directory.Exists(path))
                continue;
            _items.Add(new(path, time.GetUtcNow()));
            added++;
        }
        if (added > 0)
            Changed?.Invoke();
        return added;
    }

    public void Remove(string path)
    {
        int at = Find(path);
        if (at < 0)
            return;
        _items.RemoveAt(at);
        Changed?.Invoke();
    }

    public void Clear()
    {
        _items.Clear();
        Changed?.Invoke();
    }

    private int Find(string path) =>
        _items.FindIndex(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase));
}
