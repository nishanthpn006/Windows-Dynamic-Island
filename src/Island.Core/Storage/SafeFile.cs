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

    /// <summary>Renames to <c>.bad</c>, numbered if that is taken. Failure is ignored.</summary>
    public static void SetAside(string path)
    {
        try
        {
            string aside = path + ".bad";
            for (int n = 1; File.Exists(aside); n++)
                aside = path + ".bad" + n;
            File.Move(path, aside);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
