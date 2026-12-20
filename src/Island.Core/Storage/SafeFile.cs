namespace Island.Core.Storage;

/// <summary>Writes that cannot leave half a file behind, and a way to keep one that cannot be read.</summary>
public static class SafeFile
{
    /// <exception cref="IOException">The file could not be written; the previous one is unchanged.</exception>
    public static void Write(string path, byte[] content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + ".tmp";
        File.WriteAllBytes(temporary, content);
        if (File.Exists(path))
            File.Replace(temporary, path, destinationBackupFileName: null);
        else
            File.Move(temporary, path);
    }

    /// <summary>Renames to <c>.bad</c>. Failure is ignored: the caller carries on without the file.</summary>
    public static void SetAside(string path)
    {
        try
        {
            File.Move(path, path + ".bad", overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
