using Island.Core.Media;
using Island.Core.Settings;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Island.App.Island;

/// <summary>
/// The lyrics of the track Windows reports. Lines follow that report: one timer is set for the next
/// line, and set again on every pause, seek or track change, so nothing drifts and nothing polls.
/// A track is only looked up while its lyrics can be seen.
/// </summary>
internal sealed class LyricsPanel : Grid
{
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
    private readonly StackPanel _lines = new() { Spacing = 4 };
    private readonly TextBlock _heading = Text(13, 1), _artist = Text(11, 0.6), _caption = Text(9, 0.45),
        _message = Text(13, 0.7);
    private readonly Button _retry = new()
    {
        Content = "Try again", FontSize = 11, MinHeight = 24, Padding = new(10, 2, 10, 2),
        HorizontalAlignment = HorizontalAlignment.Center,
    };
    private const double RailWidth = 200;
    private readonly Border _frame = new() { Width = 40, Height = 40, CornerRadius = new(10) };
    private readonly Image _art = new() { Stretch = Stretch.UniformToFill };
    private readonly ImageBytes _artwork;
    private readonly FontIcon _playIcon = new() { FontSize = 18 };
    private readonly Button _play, _skip;
    private readonly StackPanel _buttons;
    private readonly Grid _rail;
    private readonly Rectangle _done = new()
    {
        Width = 0, HorizontalAlignment = HorizontalAlignment.Left,
        Fill = new SolidColorBrush(ColorHelper.FromArgb(0xFF, 0xFF, 0x6B, 0x5E)),
    };
    private readonly DispatcherQueueTimer _next, _settle;
    private LyricsService? _service;
    private MediaSnapshot? _media;
    private LyricsQuery? _wanted;
    private Lyrics? _lyrics;
    private CancellationTokenSource? _fetch;
    private int _active = -1;
    private bool _live, _synced = true, _autoScroll = true;
    private double _size = 12, _currentSize = 15;

    public void Apply(bool preferSynced, LyricsTextSize size, bool autoScroll)
    {
        (double small, double large) = size switch
        {
            LyricsTextSize.Small => (11d, 13d),
            LyricsTextSize.Large => (14d, 18d),
            _ => (12d, 15d),
        };
        if ((preferSynced, small, autoScroll) == (_synced, _size, _autoScroll))
            return;
        (_synced, _size, _currentSize, _autoScroll) = (preferSynced, small, large, autoScroll);
        Draw();
    }

    /// <summary>Timed lyrics are shown as plain ones when synced lyrics are not wanted.</summary>
    private bool Timed => _synced && _lyrics?.Kind == LyricsKind.Synced;

    public LyricsPanel()
    {
        ColumnDefinitions.Add(new() { Width = new(164) });
        ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new() { Width = GridLength.Auto });

        // A translucent layer over the island's blurred artwork: a little lighter at the top, a thin edge.
        var sheen = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) };
        sheen.GradientStops.Add(new GradientStop { Color = ColorHelper.FromArgb(0x18, 0xFF, 0xFF, 0xFF), Offset = 0 });
        sheen.GradientStops.Add(new GradientStop { Color = ColorHelper.FromArgb(0x06, 0xFF, 0xFF, 0xFF), Offset = 1 });
        var surface = new Border
        {
            CornerRadius = new(24), BorderThickness = new(1), Background = sheen, BorderBrush = Token("IslandStrokeBrush"),
        };
        SetColumnSpan(surface, 4);
        Children.Add(surface);

        // Artwork and names are also the way back to Now Playing.
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetAutomationId(_heading, "LyricsHeading");
        AutomationProperties.SetAutomationId(_artist, "LyricsArtist");
        AutomationProperties.SetAutomationId(_caption, "LyricsCaption");
        names.Children.Add(_heading);
        names.Children.Add(_artist);
        names.Children.Add(_caption);
        var cover = new Grid(); // a note stands in for a track without artwork
        cover.Children.Add(new FontIcon { Glyph = "\uE8D6", FontSize = 16, Opacity = 0.5 });
        cover.Children.Add(_art);
        _frame.Child = cover;
        _frame.Background = Token("IslandChipIconBrush");
        _artwork = new ImageBytes(_art, 96);
        var track = new Grid { ColumnSpacing = 8 };
        track.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        track.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        SetColumn(names, 1);
        track.Children.Add(_frame);
        track.Children.Add(names);
        var back = new Button
        {
            Content = track, Margin = new(10, 0, 0, 0), Padding = new(4), HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left, Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new(0), CornerRadius = new(14), VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAutomationId(back, "LyricsBack");
        AutomationProperties.SetName(back, "Back to now playing");
        back.Click += (_, _) => Closed?.Invoke();
        Children.Add(back);

        var divider = new Rectangle { Width = 1, Height = 44, Fill = Token("IslandStrokeBrush"), Margin = new(6, 0, 6, 0) };
        SetColumn(divider, 1);
        Children.Add(divider);

        _scroll.Content = _lines;
        _scroll.Margin = new(0, 6, 0, 8);
        _scroll.SizeChanged += (_, _) => Centre(animate: false);
        SetColumn(_scroll, 2);
        Children.Add(_scroll);

        var notice = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 4 };
        _message.TextAlignment = TextAlignment.Center;
        _message.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetAutomationId(_message, "LyricsMessage");
        AutomationProperties.SetLiveSetting(_message, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        _retry.Click += (_, _) => Look(immediately: true);
        notice.Children.Add(_message);
        notice.Children.Add(_retry);
        SetColumn(notice, 2);
        Children.Add(notice);

        _play = Round(_playIcon, 40, "Play", () => PlayPause?.Invoke());
        _play.Background = new SolidColorBrush(ColorHelper.FromArgb(0x33, 0xFF, 0x6B, 0x5E));
        _skip = Round(new FontIcon { Glyph = "\uEB9D", FontSize = 16 }, 32, "Next track", () => Next?.Invoke());
        AutomationProperties.SetAutomationId(_play, "LyricsPlayPause");
        AutomationProperties.SetAutomationId(_skip, "LyricsNext");
        _buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 2, Margin = new(6, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _buttons.Children.Add(_play);
        _buttons.Children.Add(_skip);
        SetColumn(_buttons, 3);
        Children.Add(_buttons);

        // How far through the track, along the lower edge.
        _rail = new Grid { Height = 2, Width = RailWidth, VerticalAlignment = VerticalAlignment.Bottom };
        _rail.Children.Add(new Rectangle { Fill = Token("IslandStrokeBrush") });
        _rail.Children.Add(_done);
        SetColumnSpan(_rail, 4);
        Children.Add(_rail);

        var queue = DispatcherQueue.GetForCurrentThread();
        _next = queue.CreateTimer();
        _next.IsRepeating = false;
        _next.Tick += (_, _) => Follow();
        // Skipping through tracks sends nothing until one stays for a moment.
        _settle = queue.CreateTimer();
        _settle.IsRepeating = false;
        _settle.Interval = TimeSpan.FromMilliseconds(600);
        _settle.Tick += (_, _) => Fetch();
    }

    public event Action? PlayPause;

    public event Action? Next;

    public void Parts(bool artwork, bool controls, bool progress)
    {
        _frame.Visibility = artwork ? Visibility.Visible : Visibility.Collapsed;
        _buttons.Visibility = controls ? Visibility.Visible : Visibility.Collapsed;
        _rail.Visibility = progress ? Visibility.Visible : Visibility.Collapsed;
    }

    public void ShowArtwork(byte[]? artwork) => _artwork.Show(artwork);

    public void ShowProgress(double fraction) => _done.Width = RailWidth * Math.Clamp(fraction, 0, 1);

    private static Button Round(FontIcon icon, double size, string name, Action click)
    {
        var button = new Button
        {
            Content = icon, Width = size, Height = size, Padding = new(0), MinWidth = 0, CornerRadius = new(size / 2),
            Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new(0),
        };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => click();
        return button;
    }

    private static Brush Token(string key) => (Brush)Application.Current.Resources[key];

    public static bool Still { get; set; }

    public event Action? Closed;

    public void Attach(LyricsService service) => _service = service;

    public void Show(MediaSnapshot media)
    {
        _media = media;
        _heading.Text = media.Title;
        _artist.Text = media.Artist;
        bool playing = media.State == PlaybackState.Playing;
        _playIcon.Glyph = playing ? "\uF8AE" : "\uF5B0";
        AutomationProperties.SetName(_play, playing ? "Pause" : "Play");
        _play.IsEnabled = media.Can(playing ? MediaControls.Pause : MediaControls.Play);
        _skip.IsEnabled = media.Can(MediaControls.Next);
        var wanted = new LyricsQuery(media.Title, media.Artist, media.Album,
            TimeSpan.FromSeconds(Math.Round(media.Duration.TotalSeconds)));
        if (wanted != _wanted)
        {
            // The last track's words go at once, whether or not the new ones can be fetched yet.
            _wanted = wanted;
            _fetch?.Cancel();
            _fetch = null;
            _lyrics = null;
            Draw();
            Look(immediately: false);
        }
        else
        {
            Follow();
        }
    }

    public void SetLive(bool live)
    {
        if (live == _live)
            return;
        _live = live;
        if (!live)
        {
            _next.Stop();
            _settle.Stop();
            return;
        }
        if (_lyrics is null or { Kind: LyricsKind.Offline or LyricsKind.Busy })
            Look(immediately: false);
        else
            Follow(force: true);
    }

    private void Look(bool immediately)
    {
        _settle.Stop();
        if (!_live || _wanted is null)
            return;
        if (_lyrics is not null)
        {
            _lyrics = null;
            Draw();
        }
        if (immediately)
            Fetch();
        else
            _settle.Start();
    }

    private async void Fetch()
    {
        if (_service is null || _wanted is not { } wanted)
            return;
        _fetch?.Cancel();
        var mine = _fetch = new CancellationTokenSource();
        Lyrics found;
        try
        {
            found = await _service.GetAsync(wanted, mine.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        if (mine != _fetch || wanted != _wanted) // another track is playing by now
            return;
        _lyrics = found;
        Draw();
    }

    private void Draw()
    {
        _next.Stop();
        _active = -1;
        _lines.Children.Clear();
        _lines.Padding = new(0); // a synced song leaves room above that plain lyrics must not keep
        var kind = _lyrics?.Kind;
        _caption.Text = kind == LyricsKind.Plain ? "Not synced" : kind == LyricsKind.Synced && !_synced ? "Synced lyrics off" : "";
        _caption.Visibility = _caption.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _message.Text = kind switch
        {
            null => "Looking for lyrics…",
            LyricsKind.Instrumental => "Instrumental",
            LyricsKind.Unavailable => "Lyrics unavailable",
            LyricsKind.Offline => "Can't reach the lyrics service",
            LyricsKind.Busy => "The lyrics service is busy. Try again shortly.",
            _ => "",
        };
        _message.Visibility = _message.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _retry.Visibility = kind is LyricsKind.Offline or LyricsKind.Busy ? Visibility.Visible : Visibility.Collapsed;

        foreach (var line in _lyrics?.Lines ?? [])
        {
            // Every line is set at the size of the current one and the others are scaled down, so a change
            // of line moves nothing around: opacity and scale ease, the text never reflows.
            var text = Text(Timed ? _currentSize : _size, Timed ? 0 : 0.85);
            text.FontWeight = Timed ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
            text.SizeChanged += (_, _) => text.CenterPoint = new((float)(text.ActualWidth / 2), (float)(text.ActualHeight / 2), 0);
            text.Text = line.Text.Length > 0 ? line.Text : Timed ? "♪" : " ";
            text.TextWrapping = TextWrapping.Wrap;
            text.MaxLines = Timed ? 2 : 0;
            text.TextAlignment = TextAlignment.Center;
            if (!Still)
            {
                text.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromMilliseconds(220) };
                text.ScaleTransition = new Vector3Transition { Duration = TimeSpan.FromMilliseconds(220) };
            }
            _lines.Children.Add(text);
        }
        _scroll.ChangeView(null, 0, null, true);
        Follow(force: true);
    }

    /// <summary>Marks the line being sung and waits for the next one.</summary>
    private void Follow() => Follow(force: false);

    private void Follow(bool force)
    {
        _next.Stop();
        if (!_live || _media is null || !Timed || _lyrics is not { } lyrics)
            return;
        var position = _media.PositionNow(DateTimeOffset.UtcNow);
        int active = Lrc.ActiveIndex(lyrics.Lines, position);
        if (active != _active || force)
        {
            _active = active;
            for (int i = 0; i < _lines.Children.Count; i++)
                Mark(i);
            Centre(animate: !force);
        }
        if (_media.State == PlaybackState.Playing && Lrc.UntilNext(lyrics.Lines, position, _media.Rate) is { } wait)
        {
            _next.Interval = wait + TimeSpan.FromMilliseconds(15); // never just short of the line
            _next.Start();
        }
    }

    /// <summary>The line being sung in full, the one before and after it faintly, the rest not at all.</summary>
    private void Mark(int index)
    {
        var line = (TextBlock)_lines.Children[index];
        bool current = index == _active;
        float scale = current ? 1f : (float)(_size / _currentSize);
        line.Scale = new System.Numerics.Vector3(scale, scale, 1);
        // Scrolling by hand is only possible with auto-scroll off, and then every line must be readable.
        bool near = _active < 0 ? index < 2 : Math.Abs(index - _active) == 1;
        line.Opacity = current ? 1 : near || !_autoScroll ? 0.45 : 0;
        AutomationProperties.SetAutomationId(line, current ? "LyricNow" : "");
    }

    /// <summary>Scrolls the line being sung to the middle. Room above and below lets the ends get there.</summary>
    private void Centre(bool animate)
    {
        if (!Timed || !_autoScroll)
        {
            _lines.Padding = new(0);
            return;
        }
        _lines.Padding = new(0, _scroll.ActualHeight / 2, 0, _scroll.ActualHeight / 2);
        if (_lines.Children.Count == 0)
            return;
        _lines.UpdateLayout();
        var line = (FrameworkElement)_lines.Children[Math.Max(0, _active)];
        double top = line.TransformToVisual(_lines).TransformPoint(default).Y;
        _scroll.ChangeView(null, top - (_scroll.ActualHeight - line.ActualHeight) / 2, null,
            !animate || Still);
    }

    private static TextBlock Text(double size, double opacity) => new()
    {
        FontSize = size,
        Opacity = opacity,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };
}
