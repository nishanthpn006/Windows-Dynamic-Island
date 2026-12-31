namespace Island.Core.Notes;

/// <summary>The one scratchpad, kept as plain text on this PC. Its contents are never logged.</summary>
public sealed class NoteStore(string directory)
{
    private readonly string _path = Path.Combine(directory, "notes.txt");

    /// <returns>Null if there is a note that cannot be read, so that nothing is written over it.</returns>
    public string? Load()
    {
        try
        {
            return File.Exists(_path) ? File.ReadAllText(_path) : "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <exception cref="IOException">The note could not be written; the previous one is unchanged.</exception>
    public void Save(string text)
    {
        Directory.CreateDirectory(directory);

        // Write beside the real file and swap, so an interrupted write cannot leave half a note.
        string temporary = _path + ".tmp";
        File.WriteAllText(temporary, text);
        File.Move(temporary, _path, overwrite: true);
    }
}
