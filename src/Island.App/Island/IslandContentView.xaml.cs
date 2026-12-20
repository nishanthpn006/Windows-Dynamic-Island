using Island.Core;
using Island.Core.Layout;
using Island.Core.Media;
using Island.Core.Notifications;
using Island.Core.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Island.App.Island;

/// <summary>
/// Everything inside the pill. Exactly one panel is laid out at a time, so cards cannot overlap. The
/// window decides size and visibility; this decides what is in it and how tall that needs to be.
/// </summary>
public sealed partial class IslandContentView : UserControl
{
    private IMediaSessionService? _media;
    private NotificationQueue? _notifications;
    private IslandContent _content;
    private IslandTab _tab;
    private bool _expanded, _hidden, _reduced, _peeking;
    private IslandSettings _settings = new();

    public IslandContentView()
    {
        InitializeComponent();
        Card.DismissRequested += () => _notifications?.Dismiss();
        HomeTab.IsChecked = true;
    }

    public event Action? QuitRequested;

    /// <summary>The open island needs another height.</summary>
    public event Action? HeightChanged;

    /// <summary>An island that opened by itself shows only what it opened for, at the old size.</summary>
    public double ExpandedHeight => _peeking ? IslandLayout.ExpandedHeight
        : _tab == IslandTab.Home ? IslandLayout.HomeHeight
        : IslandLayout.TallHeight;

    /// <summary>The element that gets the keyboard when the island is opened with it.</summary>
    public Control DefaultFocus => _content == IslandContent.Notification ? Card.DefaultFocus
        : _tab == IslandTab.Clipboard ? Clips.DefaultFocus
        : _tab == IslandTab.Files ? Files.DefaultFocus
        : _tab == IslandTab.Controls ? Controls.DefaultFocus
        : _content == IslandContent.Media ? Media.DefaultFocus
        : QuitButton;

    public bool IsSeeking => Media.IsSeeking || Controls.IsDragging;

    public ControlsView QuickControls => Controls;

    public ClipboardView Clipboard => Clips;

    public ShelfView Shelf => Files;

    public void ShowTab(IslandTab tab)
    {
        if (_tab == tab)
            return;
        _tab = tab;
        Arrange(swapped: true);
    }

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
        Arrange(swapped);
    }

    public void SetState(bool expanded, bool hidden, bool reducedMotion)
    {
        (_expanded, _hidden, _reduced) = (expanded, hidden, reducedMotion);
        Details.IsHitTestVisible = expanded;
        UpdateActivity();
    }

    /// <summary>Opening by itself starts on Home; opening by the user returns to the last tab.</summary>
    public void SetPeeking(bool peeking)
    {
        if (peeking == _peeking)
            return;
        _peeking = peeking;
        if (peeking)
            _tab = IslandTab.Home;
        Arrange(swapped: false);
    }

    /// <summary>Follows one frame of the transition. The closed look leaves as the pill starts to grow.</summary>
    public void ApplyProgress(double progress, double contentOpacity)
    {
        Details.Opacity = contentOpacity;
        double compact = Math.Clamp(1 - progress * 2, 0, 1);
        Compact.Opacity = compact;
    }

    private void Arrange(bool swapped)
    {
        bool card = _content == IslandContent.Notification; // covers whichever tab is showing
        bool home = _tab == IslandTab.Home;
        Idle.Visibility = Visible(!card && home && _content == IslandContent.Idle);
        Media.Visibility = Visible(!card && home && _content == IslandContent.Media);
        Clips.Visibility = Visible(!card && _tab == IslandTab.Clipboard);
        Files.Visibility = Visible(!card && _tab == IslandTab.Files);
        Controls.Visibility = Visible(!card && _tab == IslandTab.Controls);
        Card.Visibility = Visible(card);
        Tabs.Visibility = Visible(!_peeking);
        HomeTab.IsChecked = home;
        ClipboardTab.IsChecked = _tab == IslandTab.Clipboard;
        FilesTab.IsChecked = _tab == IslandTab.Files;
        ControlsTab.IsChecked = _tab == IslandTab.Controls;

        if (swapped && _expanded && !_reduced)
            SwapIn.Begin();
        UpdateActivity();

        if (Details.Height != ExpandedHeight)
        {
            Details.Height = ExpandedHeight;
            HeightChanged?.Invoke();
        }

        static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Nothing animates or ticks unless it can be seen.</summary>
    private void UpdateActivity()
    {
        bool playing = _content == IslandContent.Media && _media?.Current?.State == PlaybackState.Playing;
        Compact.SetBouncing(playing && !_expanded && !_hidden && !_reduced && !_settings.ReduceMotion);
        Media.SetLive(Media.Visibility == Visibility.Visible && _expanded && !_hidden);
        Clips.SetLive(Clips.Visibility == Visibility.Visible && _expanded && !_hidden);
        Files.SetLive(Files.Visibility == Visibility.Visible && _expanded && !_hidden);
        Controls.SetLive(Controls.Visibility == Visibility.Visible && _expanded && !_hidden);
    }

    private void OnTab(object sender, RoutedEventArgs e)
    {
        _tab = Enum.Parse<IslandTab>((string)((ToggleButton)sender).Tag);
        Arrange(swapped: true);
    }

    private void OnQuit(object sender, RoutedEventArgs e) => QuitRequested?.Invoke();
}
