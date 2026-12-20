using System.Text.Json;
using Island.Core.Storage;

namespace Island.Core.Shelf;

/// <summary>Keeps the references in shelf.json.</summary>
public sealed class ShelfStore(string directory)
{
    private readonly string _path = Path.Combine(directory, "shelf.json");
    private bool _unread; // there is a file that could not be read, so it must not be written over

    public IReadOnlyList<ShelfItem> Load()
    {
        try
        {
            if (!File.Exists(_path))
                return [];
            var items = JsonSerializer.Deserialize<List<ShelfItem>>(File.ReadAllBytes(_path));
            if (items is not null && items.All(i => !string.IsNullOrEmpty(i?.Path)))
                return items;
        }
        catch (JsonException)
        {
            // Handled below.
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _unread = true;
            return []; // may be fine later, so leave it where it is
        }
        SafeFile.SetAside(_path);
        return [];
    }

    /// <exception cref="IOException">The file could not be written; the previous one is unchanged.</exception>
    public void Save(IReadOnlyList<ShelfItem> items)
    {
        if (_unread)
        {
            SafeFile.SetAside(_path);
            if (File.Exists(_path))
                throw new IOException("The unreadable shelf file could not be moved aside.");
            _unread = false;
        }

        SafeFile.Write(_path, JsonSerializer.SerializeToUtf8Bytes(items));
    }

    public void Erase()
    {
        if (File.Exists(_path))
            File.Delete(_path);
    }
}
