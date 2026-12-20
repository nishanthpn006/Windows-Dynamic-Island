using System.Runtime.InteropServices.WindowsRuntime;
using Island.Core.Clipboard;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Color = global::Windows.UI.Color;
using Windows.Storage.Streams;

namespace Island.App.Island;

/// <summary>One history entry as the list shows it.</summary>
public sealed class ClipboardRow(ClipboardEntry entry, BitmapImage? thumbnail)
{
    public ClipboardEntry Entry => entry;
    public Guid Id => entry.Id;
    public BitmapImage? Thumbnail => thumbnail;
    private bool IsLink => entry.Kind == ClipboardKind.Text && ClipboardRules.IsLink(entry.Text);
    public string Type => entry.Kind == ClipboardKind.Image ? "Image" : IsLink ? "Link" : "Text";
    public Brush Ink => new SolidColorBrush(entry.Kind == ClipboardKind.Image ? Color.FromArgb(0xFF, 0x34, 0xD1, 0x6B)
        : IsLink ? Color.FromArgb(0xFF, 0xC0, 0x9A, 0xFF) : Color.FromArgb(0xFF, 0x5A, 0xB0, 0xFF));
    public Brush Band => new SolidColorBrush(entry.Kind == ClipboardKind.Image ? Color.FromArgb(0xFF, 0x14, 0x2A, 0x1C)
        : IsLink ? Color.FromArgb(0xFF, 0x22, 0x1B, 0x33) : Color.FromArgb(0xFF, 0x14, 0x22, 0x33));
    public string Time
    {
        get
        {
            var when = entry.CopiedAt.ToLocalTime();
            return when.Date == DateTime.Today ? when.ToString("t") : when.ToString("d MMM");
        }
    }

    /// <summary>Text for the card; an image shows itself.</summary>
    public string Body => entry.Text is null ? "" : Preview;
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
        var bitmap = new BitmapImage { DecodePixelHeight = 144 };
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
