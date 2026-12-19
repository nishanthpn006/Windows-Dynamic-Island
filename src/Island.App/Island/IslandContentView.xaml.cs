using Island.Core;
using Island.Core.Media;
using Island.Core.Notifications;
using Island.Core.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Island.App.Island;

/// <summary>
/// Everything inside the pill. Exactly one of idle, media or notification is laid out at a time,
/// so cards cannot overlap. The window decides size and visibility; this decides what is in it.
/// </summary>
public sealed partial class IslandContentView : UserControl
{
    private IMediaSessionService? _media;
    private NotificationQueue? _notifications;
    private IslandContent _content;
    private bool _expanded, _hidden, _reduced;
    private IslandSettings _settings = new();

    public IslandContentView()
    {
        InitializeComponent();
        Card.DismissRequested += () => _notifications?.Dismiss();
    }

    public event Action? QuitRequested;

    /// <summary>The element that gets the keyboard when the island is opened with it.</summary>
    public Control DefaultFocus => _content switch
    {
        IslandContent.Media => Media.DefaultFocus,
        IslandContent.Notification => Card.DefaultFocus,
        _ => QuitButton,
    };

    public bool IsSeeking => Media.IsSeeking;

    /// <summary>For the warm-up render, so the first opening does not pay for it.</summary>
    public FrameworkElement Warmup => Details;

    /// <summary>Stops the timers; a late tick would crash the process on exit.</summary>
    public void Stop()
    {
        Compact.SetBouncing(false);
        Media.SetLive(false);
    }

    public void Attach(IMediaSessionService media, NotificationQueue notifications)
    {
        (_media, _notifications) = (media, notifications);
        Media.Attach(media);
    }

    public void Refresh(IslandSettings settings)
    {
        _settings = settings;
        var media = _media?.Current;
        var notification = _notifications?.Current;
        var content = Presentation.Choose(notification, media, settings);
        bool swapped = content != _content;
        _content = content;

        if (content == IslandContent.Media)
            Media.Show(media!);
        else if (content == IslandContent.Notification)
            Card.Show(notification!, settings.NotificationPreviews);
        Compact.Show(content, media, notification);

        Idle.Visibility = Visible(content == IslandContent.Idle);
        Media.Visibility = Visible(content == IslandContent.Media);
        Card.Visibility = Visible(content == IslandContent.Notification);
        if (swapped && _expanded && !_reduced)
            SwapIn.Begin();
        UpdateActivity();

        static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetState(bool expanded, bool hidden, bool reducedMotion)
    {
        (_expanded, _hidden, _reduced) = (expanded, hidden, reducedMotion);
        Details.IsHitTestVisible = expanded;
        UpdateActivity();
    }

    /// <summary>Follows one frame of the transition. The closed look leaves as the pill starts to grow.</summary>
    public void ApplyProgress(double progress, double contentOpacity)
    {
        Details.Opacity = contentOpacity;
        double compact = Math.Clamp(1 - progress * 2, 0, 1);
        Compact.Opacity = compact;
        Compact.Visibility = compact > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Nothing animates or ticks unless it can be seen.</summary>
    private void UpdateActivity()
    {
        bool playing = _content == IslandContent.Media && _media?.Current?.State == PlaybackState.Playing;
        Compact.SetBouncing(playing && !_expanded && !_hidden && !_reduced && !_settings.ReduceMotion);
        Media.SetLive(_content == IslandContent.Media && _expanded && !_hidden);
    }

    private void OnQuit(object sender, RoutedEventArgs e) => QuitRequested?.Invoke();
}
