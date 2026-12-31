using Island.Core.Widgets;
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
    private bool _expanded, _hidden, _reduced;
    private bool _recording;
    private IslandSettings _settings = new();

    public IslandContentView()
    {
        InitializeComponent();
        Media.LayoutChanged += () => Arrange(swapped: true);
        HomeTab.IsChecked = true;
        _backdrop = new ImageBytes(BackdropArt, 6);
        Recent.OpenRequested += item => NotificationOpenRequested?.Invoke(item);
        Messages.OpenRequested += item => NotificationOpenRequested?.Invoke(item);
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

    /// <summary>The open island needs another height or width.</summary>
    public event Action? HeightChanged;

    /// <summary>An island that opened by itself shows only what it opened for, at the old size.</summary>
    public double ExpandedHeight => ShowsLyrics ? IslandLayout.LyricsHeight - (_tabs.Peeking ? IslandLayout.TabRowHeight : 0)
        : _tabs.Peeking ? IslandLayout.ExpandedHeight
        : IslandLayout.TabHeight(_tabs.Shown);

    public double ExpandedWidth => ShowsLyrics ? IslandLayout.LyricsWidth : IslandLayout.ExpandedWidth;

    private bool ShowsLyrics => _tabs.Shown == IslandTab.Home && _content == IslandContent.Media
        && Media.ShowingLyrics;

    /// <summary>The element that gets the keyboard when the island is opened with it.</summary>
    public Control DefaultFocus => _tabs.Shown == IslandTab.Notifications ? NotificationsTab
        : _tabs.Shown == IslandTab.Communication ? CommunicationTab
        : _tabs.Shown == IslandTab.Websites ? Sites.DefaultFocus
        : _tabs.Shown == IslandTab.Shortcuts ? Launch.DefaultFocus
        : _tabs.Shown == IslandTab.Audio ? Sound.DefaultFocus
        : _tabs.Shown == IslandTab.Clipboard ? Clips.DefaultFocus
        : _tabs.Shown == IslandTab.Files ? Files.DefaultFocus
        : _tabs.Shown == IslandTab.Notes ? Note
        : _tabs.Shown == IslandTab.Controls ? Controls.DefaultFocus
        : _tabs.Shown == IslandTab.Widgets ? Widgets.DefaultFocus
        : _content == IslandContent.Media ? Media.DefaultFocus
        : QuitButton;

    public bool IsSeeking => Media.IsDragging || Controls.IsDragging;

    public ControlsView QuickControls => Controls;

    public ClipboardView Clipboard => Clips;

    public ShelfView Shelf => Files;

    public TextBox NoteBox => Note;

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
        Media.SetLive(false);
        Controls.SetLive(false);
        Widgets.SetLive(false);
    }

    public event Action<NotificationItem>? NotificationOpenRequested;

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

    internal void Attach(LyricsService lyrics) => Media.Attach(lyrics);

    internal void Attach(WidgetsFeature widgets)
    {
        _widgets = widgets;
        Widgets.Attach(widgets);
    }

    /// <summary>The only thing a closed island shows: a recording in progress. Otherwise it is not there at all.</summary>
    public bool HasIndicator => _recording;

    /// <summary>Null when not recording.</summary>
    public void ShowRecording(string? elapsed)
    {
        _recording = elapsed is not null;
        Compact.ShowRecording(elapsed);
        Launch.ShowRecording(elapsed);
    }

    public void Refresh(IslandSettings settings)
    {
        _settings = settings;
        Media.AllowVolume(settings.ShowVolume);
        Media.Apply(settings);
        var media = _media?.Current;
        var content = Presentation.Choose(media, settings);
        bool swapped = content != _content;
        _content = content;

        _backdrop.Show(media?.Artwork);
        if (content == IslandContent.Media)
            Media.Show(media!);
        Arrange(swapped);
    }

    public void SetState(bool expanded, bool hidden, bool reducedMotion)
    {
        bool opening = expanded && !_expanded;
        (_expanded, _hidden, _reduced) = (expanded, hidden, reducedMotion);
        if (opening)
            Arrange(swapped: false);
        Details.IsHitTestVisible = expanded;
        CardRowScroll.Still = reducedMotion || _settings.ReduceMotion;
        LyricsPanel.Still = CardRowScroll.Still;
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
        double compact = HasIndicator ? Math.Clamp(1 - progress * 2, 0, 1) : 0;
        Compact.Opacity = compact;
    }

    private void Arrange(bool swapped)
    {
        var tab = _tabs.Shown;
        bool home = tab == IslandTab.Home;
        Idle.Visibility = Visible(home && _content == IslandContent.Idle);
        Media.Visibility = Visible(home && _content == IslandContent.Media);
        Clips.Visibility = Visible(tab == IslandTab.Clipboard);
        Files.Visibility = Visible(tab == IslandTab.Files);
        Note.Visibility = Visible(tab == IslandTab.Notes);
        Controls.Visibility = Visible(tab == IslandTab.Controls);
        Widgets.Visibility = Visible(tab == IslandTab.Widgets);
        Sites.Visibility = Visible(tab == IslandTab.Websites);
        Launch.Visibility = Visible(tab == IslandTab.Shortcuts);
        Sound.Visibility = Visible(tab == IslandTab.Audio);
        Messages.Visibility = Visible(tab == IslandTab.Communication);
        if (tab == IslandTab.Communication && _notifications is { } all)
            Messages.Show(all.Recent, _settings.NotificationPreviews);
        Recent.Visibility = Visible(tab == IslandTab.Notifications);
        if (tab == IslandTab.Notifications && _notifications is { } queue)
            Recent.Show(queue.Recent, _settings.NotificationPreviews);
        // The artwork stays behind the lyrics, only dimmer, so that it never competes with them.
        Backdrop.Visibility = Media.Visibility;
        BackdropArt.Opacity = Media.ShowingLyrics ? 0.3 : 0.6;
        Tabs.Visibility = Visible(!_tabs.Peeking);
        HomeTab.IsChecked = home;
        ClipboardTab.IsChecked = tab == IslandTab.Clipboard;
        FilesTab.IsChecked = tab == IslandTab.Files;
        NotesTab.IsChecked = tab == IslandTab.Notes;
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

        double radius = _settings.CornerRadius, top = _settings.Mode == IslandMode.Notch ? 0 : radius;
        Backdrop.CornerRadius = new CornerRadius(top, top, radius, radius);
        if (Details.Height != ExpandedHeight || Details.Width != ExpandedWidth)
        {
            (Details.Height, Details.Width) = (ExpandedHeight, ExpandedWidth);
            HeightChanged?.Invoke();
        }

        static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Nothing animates or ticks unless it can be seen.</summary>
    private void UpdateActivity()
    {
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
        Media.CloseLyrics(); // choosing a section, Music included, leaves the lyrics
        _tabs.Selected = Enum.Parse<IslandTab>((string)((ToggleButton)sender).Tag);
        Arrange(swapped: true);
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
