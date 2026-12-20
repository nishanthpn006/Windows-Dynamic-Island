using System.Security.Cryptography;
using System.Text.Json;
using Island.Core.Storage;

namespace Island.Core.Clipboard;

/// <summary>
/// One encrypted file per entry, so a change rewrites only what changed. Not thread safe: callers
/// load once, then save from one queue.
/// </summary>
public sealed class ClipboardStore(string directory, IDataProtector protector)
{
    private readonly Dictionary<Guid, ClipboardEntry> _saved = [];

    public IReadOnlyList<ClipboardEntry> Load()
    {
        List<ClipboardEntry> entries = [];
        if (!Directory.Exists(directory))
            return entries;

        foreach (string path in Directory.GetFiles(directory, "*.clip"))
        {
            try
            {
                var entry = JsonSerializer.Deserialize<ClipboardEntry>(protector.Unprotect(File.ReadAllBytes(path)));
                if (entry is null || (entry.Text is null && entry.Png is null))
                    throw new JsonException();
                entries.Add(entry);
                _saved[entry.Id] = entry;
            }
            catch (Exception e) when (e is JsonException or CryptographicException)
            {
                SafeFile.SetAside(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // May be readable later, so leave it where it is.
            }
        }
        return entries;
    }

    /// <exception cref="IOException">Something could not be written or removed.</exception>
    public void Save(IReadOnlyList<ClipboardEntry> entries)
    {
        foreach (var gone in _saved.Keys.Except(entries.Select(e => e.Id)).ToList())
        {
            File.Delete(PathOf(gone));
            _saved.Remove(gone);
        }
        foreach (var entry in entries)
        {
            if (_saved.TryGetValue(entry.Id, out var old) && old == entry)
                continue;
            SafeFile.Write(PathOf(entry.Id), protector.Protect(JsonSerializer.SerializeToUtf8Bytes(entry)));
            _saved[entry.Id] = entry;
        }
    }

    /// <summary>Removes every stored trace, set-aside and unfinished files too.</summary>
    public void Erase()
    {
        _saved.Clear();
        if (!Directory.Exists(directory))
            return;
        foreach (string path in Directory.GetFiles(directory, "*.clip*"))
            File.Delete(path);
    }

    private string PathOf(Guid id) => Path.Combine(directory, id.ToString("N") + ".clip");
}
