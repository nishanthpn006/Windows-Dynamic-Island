using Island.Core.Shelf;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Island.App.Island;

/// <summary>One shelf file as the list shows it. Before it has been looked at, only the name is known.</summary>
public sealed class ShelfRow(string path, ShelfFileInfo? info, string? type, BitmapImage? thumbnail)
{
    public string Path => path;
    public bool Available => info?.Status == ShelfStatus.Available;
    public BitmapImage? Thumbnail => thumbnail;
    public string Glyph => info is null || Available ? "\uE8A5" : "\uE7BA";
    public string FileName => System.IO.Path.GetFileName(path);
    public string FullPath => path;
    public string Type
    {
        get
        {
            string extension = System.IO.Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
            return info is not null && !Available ? "Unavailable" : type ?? (extension.Length > 0 ? extension + " file" : "File");
        }
    }
    public string Meta => info is null ? "Checking…" : Available ? Size(info.Size) : Detail;
    public double Fade => info is null || Available ? 1 : 0.6;

    public string Detail
    {
        get
        {
            if (info is null)
                return "Checking…";
            if (info.Status != ShelfStatus.Available)
                return info.Status == ShelfStatus.Missing ? "Not found: moved, renamed or deleted" : "Cannot be reached";

            string extension = System.IO.Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
            string kind = type ?? (extension.Length > 0 ? extension + " file" : "File");
            return $"{kind} · {Size(info.Size)} · {info.Modified.ToLocalTime():d MMM yyyy}";
        }
    }

    public override string ToString() => $"{FileName}, {Detail}";

    private static string Size(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        < 1024 * 1024 * 1024 => $"{bytes / (1024.0 * 1024):0.#} MB",
        _ => $"{bytes / (1024.0 * 1024 * 1024):0.#} GB",
    };
}
