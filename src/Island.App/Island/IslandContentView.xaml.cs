using Island.Core.Widgets;
using BatteryRules = Island.Core.Widgets.Battery;
using Island.Core;
using Island.Core.Display;
using Island.Platform.Windows.Controls;
using Island.Core.Layout;
using Island.Core.Media;
using Island.Core.Notifications;
using Island.Core.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using VirtualKey = global::Windows.System.VirtualKey;

namespace Island.App.Island;

/// <summary>
/// Everything inside the pill. Exactly one panel is laid out at a time, so cards cannot overlap. The
/// window decides size and visibility; this decides what is in it and how tall that needs to be.
/// </summary>
public sealed partial class IslandContentView : UserControl
{
    private IMediaSessionService? _media;
    private WidgetsFeature? _widgets;
    private AudioService? _audio, _microphone;
    private NotificationQueue? _notifications;
    private IslandContent _content;
    private readonly ImageBytes _backdrop;
    private readonly TabSelection _tabs = new();
    private bool _expanded, _hidden, _reduced, _busy;
    private bool _hovering;
    private IslandSettings _settings = new();

    public IslandContentView()
    {
        InitializeComponent();
        Card.DismissRequested += () => _notifications?.Dismiss();
        HomeTab.IsChecked = true;
        _backdrop = new ImageBytes(BackdropArt, 6);
        Recent.DismissRequested += id => _notifications?.Remove(id);
        Recent.ClearRequested += () => _notifications?.Clear();
        Messages.MessagesOnly = true;
        Messages.DismissRequested += id => _notifications?.Remove(id);
        Messages.ClearRequested += () =>
        {
            foreach (uint id in Messages.Listed)
                _notifications?.Remove(id);
        };
    }

    public event Action? QuitRequested;

    public event Action? SettingsRequested;

    /// <summary>The open island needs another height.</summary>
    public event Action? HeightChanged;

    /// <summary>An island that opened by itself shows only what it opened for, at the old size.</summary>
    public double ExpandedHeight => _tabs.Peeking ? IslandLayout.ExpandedHeight
        : IslandLayout.TabHeight(_tabs.Shown);

    /// <summary>The element that gets the keyboard when the island is opened with it.</summary>
    public Control DefaultFocus => ShowsCard ? Card.DefaultFocus
        : _tabs.Shown == IslandTab.Notifications ? NotificationsTab
        : _tabs.Shown == IslandTab.Communication ? CommunicationTab
        : _tabs.Shown == IslandTab.Websites ? Sites.DefaultFocus
        : _tabs.Shown == IslandTab.Shortcuts ? Launch.DefaultFocus
        : _tabs.Shown == IslandTab.Audio ? Sound.DefaultFocus
        : _tabs.Shown == IslandTab.Clipboard ? Clips.DefaultFocus
        : _tabs.Shown == IslandTab.Files ? Files.DefaultFocus
        : _tabs.Shown == IslandTab.Controls ? Controls.DefaultFocus
        : _tabs.Shown == IslandTab.Widgets ? Widgets.DefaultFocus
        : _content == IslandContent.Media ? Media.DefaultFocus
        : QuitButton;

    public bool IsSeeking => Media.IsDragging || Controls.IsDragging;

    public ControlsView QuickControls => Controls;

    public ClipboardView Clipboard => Clips;

    public ShelfView Shelf => Files;

    public WebsitesView Websites => Sites;

    public ShortcutsView Launcher => Launch;

    public void ShowTab(IslandTab tab)
    {
        if (_tabs.Selected == tab)
            return;
        _tabs.Selected = tab;
        Arrange(swapped: true);
    }

    /// <summary>For the warm-up render, so the first opening does not pay for it.</summary>
    public FrameworkElement Warmup => Details;

    /// <summary>Stops the timers; a late tick would crash the process on exit.</summary>
    public void Stop()
    {
        Compact.SetBouncing(false);
        Media.SetLive(false);
        Controls.SetLive(false);
        Widgets.SetLive(false);
    }

    public void Attach(IMediaSessionService media, NotificationQueue notifications)
    {
        (_media, _notifications) = (media, notifications);
        Media.Attach(media);
    }

    internal void Attach(AudioService audio, AudioService microphone, Func<DisplayInfo?> display)
    {
        (_audio, _microphone) = (audio, microphone);
        Sound.Attach(audio, microphone);
        Media.Attach(audio);
        Controls.Attach(audio, display);
    }

    internal void Attach(WidgetsFeature widgets)
    {
        _widgets = widgets;
        Widgets.Attach(widgets);
        widgets.Updated += ShowPill;
    }

    /// <summary>The closed island has a clock that pointing at it reveals.</summary>
    public bool HasClock => _content == IslandContent.Idle && _settings.Widgets.ClockInPill;

    /// <summary>Null when not recording.</summary>
    public void ShowRecording(string? elapsed)
    {
        Compact.ShowRecording(elapsed);
        Launch.ShowRecording(elapsed);
    }

    /// <summary>The pointer is resting on the closed island.</summary>
    public void SetHovering(bool hovering)
    {
        if (hovering == _hovering)
            return;
        _hovering = hovering;
        Compact.RevealClock(hovering, animate: !_reduced && !_settings.ReduceMotion);
        UpdateActivity();
    }

    private void ShowPill()
    {
        bool idle = _content == IslandContent.Idle;
        var battery = _widgets?.Battery;
        Compact.ShowIdle(
            HasClock ? ClockText.Time(DateTime.Now, _settings.Widgets.ClockFormat, seconds: false) : null,
            idle && _settings.Widgets.BatteryWarning && BatteryRules.IsLow(battery) ? Format.Percent(battery!.Percent) : null);
    }

    public void Refresh(IslandSettings settings)
    {
        _settings = settings;
        Media.AllowVolume(settings.ShowVolume);
        double top = settings.Mode == IslandMode.Notch ? 0 : IslandLayout.ExpandedRadius;
        Backdrop.CornerRadius = new CornerRadius(top, top, IslandLayout.ExpandedRadius, IslandLayout.ExpandedRadius);
        var media = _media?.Current;
        var notification = _notifications?.Current;
        var content = Presentation.Choose(notification, media, settings);
        bool swapped = content != _content;
        _content = content;

        _backdrop.Show(media?.Artwork);
        if (content == IslandContent.Media)
            Media.Show(media!);
        else if (content == IslandContent.Notification)
            Card.Show(notification!, settings.NotificationPreviews);
        Compact.Show(content, media, notification);
        ShowPill();
        Arrange(swapped);
    }

    public void SetState(bool expanded, bool hidden, bool reducedMotion)
    {
        (_expanded, _hidden, _reduced) = (expanded, hidden, reducedMotion);
        Details.IsHitTestVisible = expanded;
        CardRowScroll.Still = reducedMotion || _settings.ReduceMotion;
        UpdateActivity();
    }

    /// <summary>Opening by itself starts on Home; opening by the user returns to the last tab.</summary>
    public void SetPeeking(bool peeking)
    {
        if (peeking == _tabs.Peeking)
            return;
        _tabs.Peeking = peeking;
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
        bool card = ShowsCard; // covers whichever tab is showing
        var tab = _tabs.Shown;
        bool home = tab == IslandTab.Home;
        Idle.Visibility = Visible(!card && home && _content == IslandContent.Idle);
        Media.Visibility = Visible(!card && home && _content == IslandContent.Media);
        Clips.Visibility = Visible(!card && tab == IslandTab.Clipboard);
        Files.Visibility = Visible(!card && tab == IslandTab.Files);
        Controls.Visibility = Visible(!card && tab == IslandTab.Controls);
        Widgets.Visibility = Visible(!card && tab == IslandTab.Widgets);
        Card.Visibility = Visible(card);
        Sites.Visibility = Visible(!card && tab == IslandTab.Websites);
        Launch.Visibility = Visible(!card && tab == IslandTab.Shortcuts);
        Sound.Visibility = Visible(!card && tab == IslandTab.Audio);
        Messages.Visibility = Visible(!card && tab == IslandTab.Communication);
        if (tab == IslandTab.Communication && _notifications is { } all)
            Messages.Show(all.Recent, _settings.NotificationPreviews);
        Recent.Visibility = Visible(!card && tab == IslandTab.Notifications);
        if (tab == IslandTab.Notifications && _notifications is { } queue)
            Recent.Show(queue.Recent, _settings.NotificationPreviews);
        Backdrop.Visibility = Media.Visibility;
        Tabs.Visibility = Visible(!_tabs.Peeking);
        HomeTab.IsChecked = home;
        ClipboardTab.IsChecked = tab == IslandTab.Clipboard;
        FilesTab.IsChecked = tab == IslandTab.Files;
        ControlsTab.IsChecked = tab == IslandTab.Controls;
        WidgetsTab.IsChecked = tab == IslandTab.Widgets;
        NotificationsTab.IsChecked = tab == IslandTab.Notifications;
        WebsitesTab.IsChecked = tab == IslandTab.Websites;
        CommunicationTab.IsChecked = tab == IslandTab.Communication;
        ShortcutsTab.IsChecked = tab == IslandTab.Shortcuts;
        AudioTab.IsChecked = tab == IslandTab.Audio;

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
        _widgets?.SetPillClock(HasClock && _hovering && !_expanded && !_hidden); // only a clock in view ticks
        bool media = Media.Visibility == Visibility.Visible && _expanded && !_hidden;
        bool controls = Controls.Visibility == Visibility.Visible && _expanded && !_hidden;
        bool sound = Sound.Visibility == Visibility.Visible && _expanded && !_hidden;
        _audio?.SetLive(media || controls || sound); // a level is followed only while it can be seen
        _microphone?.SetLive(sound);
        Sites.SetLive(Sites.Visibility == Visibility.Visible && _expanded && !_hidden);
        Launch.SetLive(Launch.Visibility == Visibility.Visible && _expanded && !_hidden);
        Media.SetLive(media);
        Clips.SetLive(Clips.Visibility == Visibility.Visible && _expanded && !_hidden);
        Files.SetLive(Files.Visibility == Visibility.Visible && _expanded && !_hidden);
        Controls.SetLive(controls);
        Widgets.SetLive(Widgets.Visibility == Visibility.Visible && _expanded && !_hidden);
    }

    private void OnTab(object sender, RoutedEventArgs e)
    {
        _tabs.Selected = Enum.Parse<IslandTab>((string)((ToggleButton)sender).Tag);
        Arrange(swapped: true);
    }

    private bool ShowsCard => _content == IslandContent.Notification && !_busy && !Lists(_notifications?.Current);

    /// <summary>A card is not needed over a list that already shows the same notification.</summary>
    private bool Lists(NotificationItem? item) => _tabs.Shown == IslandTab.Notifications
        || (_tabs.Shown == IslandTab.Communication && item is not null && MessagingApps.Includes(item.AppName));

    /// <summary>While the user is typing, dragging or picking files, a card waits instead of covering that.</summary>
    public void SetBusy(bool busy)
    {
        if (busy == _busy)
            return;
        _busy = busy;
        Arrange(swapped: _content == IslandContent.Notification);
    }

    /// <summary>Ctrl+Tab from anywhere in the island; left and right while on a tab.</summary>
    public void MoveTab(int step)
    {
        if (_tabs.Peeking)
            return;
        _tabs.Move(step);
        Arrange(swapped: true);
        TabButton(_tabs.Selected).Focus(FocusState.Keyboard);
    }

    private Control TabButton(IslandTab tab) => (Control)Tabs.Children[(int)tab];

    private void OnTabKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.Left or VirtualKey.Right))
            return;
        MoveTab(e.Key == VirtualKey.Left ? -1 : 1);
        e.Handled = true;
    }

    private void OnQuit(object sender, RoutedEventArgs e) => QuitRequested?.Invoke();

    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();
}
