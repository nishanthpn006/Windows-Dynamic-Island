using System.Runtime.InteropServices.WindowsRuntime;
using Island.Core.Clipboard;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace Island.App.Island;

/// <summary>One history entry as the list shows it.</summary>
public sealed class ClipboardRow(ClipboardEntry entry, BitmapImage? thumbnail)
{
    public ClipboardEntry Entry => entry;
    public Guid Id => entry.Id;
    public BitmapImage? Thumbnail => thumbnail;
    public string Glyph => entry.Kind == ClipboardKind.Text ? "\uE8A5" : "\uEB9F";
    public string PinGlyph => entry.Pinned ? "\uE841" : "\uE718";
    public string PinName => entry.Pinned ? "Unpin entry" : "Pin entry";

    public string Preview => entry.Text is { } text
        ? string.Join(' ', text[..Math.Min(text.Length, 200)].Split(default(char[]), StringSplitOptions.RemoveEmptyEntries))
        : "Image";

    public string Detail
    {
        get
        {
            var when = entry.CopiedAt.ToLocalTime();
            string time = when.Date == DateTime.Today ? when.ToString("t") : when.ToString("d MMM, t");
            return $"{entry.Kind} · {time}{(entry.Pinned ? " · Pinned" : "")}";
        }
    }

    public string Name => $"{Preview}, {Detail}";

    /// <summary>What a screen reader announces for the list item.</summary>
    public override string ToString() => Name;

    internal static BitmapImage Picture(byte[] png)
    {
        var bitmap = new BitmapImage { DecodePixelHeight = 64 };
        Load(bitmap, png);
        return bitmap;

        static async void Load(BitmapImage bitmap, byte[] bytes)
        {
            try
            {
                using var stream = new InMemoryRandomAccessStream();
                await stream.WriteAsync(bytes.AsBuffer());
                stream.Seek(0);
                await bitmap.SetSourceAsync(stream);
            }
            catch (Exception) // not a picture: the icon behind it shows instead
            {
            }
        }
    }
}
