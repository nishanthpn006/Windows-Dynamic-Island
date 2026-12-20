using Island.Core;
using Island.Core.Notifications;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Island.App.Island;

/// <summary>
/// What a closed island that has to show itself shows: a recording, or a notification kept compact.
/// </summary>
public sealed partial class CompactView : UserControl
{
    private readonly ImageBytes _icon;

    public CompactView()
    {
        InitializeComponent();
        _icon = new ImageBytes(Artwork, 48);
    }

    public void Show(IslandContent content, NotificationItem? notification)
    {
        bool shown = content == IslandContent.Notification;
        ArtworkFrame.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        _icon.Show(shown ? notification?.Icon : null);
        Label.Text = shown ? notification?.AppName ?? "" : "";
    }

    /// <summary>Null when not recording.</summary>
    public void ShowRecording(string? elapsed)
    {
        Recording.Visibility = elapsed is null ? Visibility.Collapsed : Visibility.Visible;
        RecordingText.Text = elapsed ?? "";
    }
}
