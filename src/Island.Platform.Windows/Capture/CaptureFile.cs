namespace Island.Platform.Windows.Capture;

/// <summary>A new, dated file that replaces nothing, in the first folder that accepts it.</summary>
internal static class CaptureFile
{
    // Controlled folder access refuses apps it does not know in Pictures and Videos, and tells the user
    // each time, so a folder that refused is not tried again until the app is restarted.
    private static readonly HashSet<string> Refused = new(StringComparer.OrdinalIgnoreCase);

    public static FileStream Create(IReadOnlyList<string> folders, string what, string extension)
    {
        string name = $"{what} {DateTime.Now:yyyy-MM-dd HHmmss}";
        for (int n = 0; ; n++)
        {
            string folder = folders[n];
            bool last = n == folders.Count - 1;
            if (!last && Refused.Contains(folder))
                continue;
            try
            {
                // Opened as ordinary files: the Windows storage API failed on a folder kept by OneDrive.
                Directory.CreateDirectory(folder);
                return New(folder, name, extension);
            }
            catch (Exception e) when (!last && e is IOException or UnauthorizedAccessException)
            {
                Refused.Add(folder);
            }
        }
    }

    private static FileStream New(string folder, string name, string extension)
    {
        for (int n = 1; ; n++)
        {
            string path = Path.Combine(folder, n == 1 ? name + extension : $"{name} ({n}){extension}");
            if (!File.Exists(path))
                return new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read);
        }
    }
}
