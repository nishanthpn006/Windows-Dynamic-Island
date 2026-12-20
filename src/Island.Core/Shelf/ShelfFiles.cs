namespace Island.Core.Shelf;

public enum ShelfStatus { Available, Missing, Inaccessible }

public sealed record ShelfFileInfo(ShelfStatus Status, long Size = 0, DateTimeOffset Modified = default);

/// <summary>Looks at a referenced file, without opening it.</summary>
public static class ShelfFiles
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    /// <summary>Off the calling thread: a dead network share can take a long time to say no.</summary>
    public static async Task<ShelfFileInfo> InspectAsync(string path)
    {
        try
        {
            return await Task.Run(() => Inspect(path)).WaitAsync(Patience);
        }
        catch (TimeoutException)
        {
            return new(ShelfStatus.Inaccessible);
        }
    }

    private static ShelfFileInfo Inspect(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return new(ShelfStatus.Available, file.Length, file.LastWriteTimeUtc);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or ArgumentException)
        {
            return new(ShelfStatus.Missing);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new(ShelfStatus.Inaccessible);
        }
    }
}
