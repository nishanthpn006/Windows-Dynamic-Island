using Island.Core;
using Island.Core.Media;
using Island.Core.Notifications;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Island.App.Island;

/// <summary>What the closed island shows: nothing, the track, or who sent a notification.</summary>
public sealed partial class CompactView : UserControl
{
    private readonly ImageBytes _artwork;
    private bool _bouncing;

    public CompactView()
    {
        InitializeComponent();
        _artwork = new ImageBytes(Artwork, 48);
    }

    public void Show(IslandContent content, MediaSnapshot? media, NotificationItem? notification)
    {
        bool isMedia = content == IslandContent.Media;
        ArtworkFrame.Visibility = content == IslandContent.Idle ? Visibility.Collapsed : Visibility.Visible;
        Glyph.Glyph = isMedia ? "\uE8D6" : "\uEA8F";
        Bars.Visibility = isMedia ? Visibility.Visible : Visibility.Collapsed;
        _artwork.Show(isMedia ? media?.Artwork : notification?.Icon);
        Label.Text = content == IslandContent.Notification ? notification?.AppName ?? "" : "";
    }

    public void SetBouncing(bool bouncing)
    {
        if (bouncing == _bouncing)
            return;
        _bouncing = bouncing;
        if (bouncing)
            Bounce.Begin();
        else
            Bounce.Stop(); // the bars return to their resting heights
    }
}
