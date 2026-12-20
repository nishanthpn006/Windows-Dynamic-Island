using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Streams;

namespace Island.Platform.Windows.Shelf;

/// <summary>What Windows knows about a file: its type name, its picture, and how to open it.</summary>
public static class WindowsShelfFiles
{
    private const uint PictureSize = 64;

    /// <summary>Opens with the default program, as a double click would, so Windows' warnings apply.</summary>
    public static bool Open(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(path) ?? "",
            })?.Dispose();
            return true;
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>The type as Explorer names it, and a thumbnail or icon. Null parts could not be read.</summary>
    public static async Task<(string? Type, byte[]? Picture)> DescribeAsync(string path, bool picture)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            if (!picture)
                return (file.DisplayType, null);

            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.ListView, PictureSize);
            if (thumbnail is null || thumbnail.Size == 0)
                return (file.DisplayType, null);
            var bytes = new byte[thumbnail.Size];
            await thumbnail.ReadAsync(bytes.AsBuffer(), (uint)bytes.Length, InputStreamOptions.None);
            return (file.DisplayType, bytes);
        }
        catch (Exception) // gone, locked away or unreadable: the row shows without it
        {
            return (null, null);
        }
    }
}
