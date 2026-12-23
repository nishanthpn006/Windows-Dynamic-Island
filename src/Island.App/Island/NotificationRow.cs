using Island.Core.Notifications;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Color = global::Windows.UI.Color;

namespace Island.App.Island;

/// <summary>One card of the notification list. With previews off, only who it is from.</summary>
public sealed class NotificationRow(RecentNotification recent, bool preview, DateTimeOffset now)
{
    // One steady color per app, so the cards can be told apart at a glance.
    private static readonly Color[] Palette =
    [
        Color.FromArgb(0xFF, 0xE5, 0x2E, 0x5C), Color.FromArgb(0xFF, 0xC9, 0x9A, 0x00), Color.FromArgb(0xFF, 0x1F, 0x74, 0xD0),
        Color.FromArgb(0xFF, 0x1E, 0x9E, 0x57), Color.FromArgb(0xFF, 0x7C, 0x4D, 0xD6),
    ];

    private NotificationItem Item => recent.Item;

    public uint Id => Item.Id;
    public NotificationItem Source => Item;
    private string App => Item.AppName.Length > 0 ? Item.AppName : "Notification";
    public string Title => !preview || Item.Title.Length == 0 ? App : Item.Title;
    public string Body => !preview ? "New notification" : Item.Body.Length == 0 ? App
        : Item.Title.Length == 0 ? Item.Body : $"{App} · {Item.Body}";

    public string When
    {
        get
        {
            var age = now - recent.At;
            return age < TimeSpan.FromMinutes(1) ? "now"
                : age < TimeSpan.FromHours(1) ? $"{(int)age.TotalMinutes} min"
                : recent.At.ToLocalTime().ToString("t");
        }
    }

    public Brush Tint => new SolidColorBrush(Palette[(int)((uint)App.Sum(c => c) % Palette.Length)]);

    public BitmapImage? Icon => Item.Icon is { } png ? ClipboardRow.Picture(png) : null;

    public string Name => $"{Title}, {Body}, {When}";

    public override string ToString() => Name;
}
