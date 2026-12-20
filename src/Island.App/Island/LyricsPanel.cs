using Island.Core.Media;
using Island.Core.Settings;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Island.App.Island;

/// <summary>
/// The lyrics of the track Windows reports. Lines follow that report: one timer is set for the next
/// line, and set again on every pause, seek or track change, so nothing drifts and nothing polls.
/// A track is only looked up while its lyrics can be seen.
/// </summary>
internal sealed class LyricsPanel : Grid
{
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
    private readonly StackPanel _lines = new() { Spacing = 6 };
    private readonly TextBlock _heading = Text(12, 0.7), _caption = Text(10, 0.5), _message = Text(14, 0.7);
    private readonly Button _retry = new() { Content = "Try again", HorizontalAlignment = HorizontalAlignment.Center };
    private readonly DispatcherQueueTimer _next, _settle;
    private LyricsService? _service;
    private MediaSnapshot? _media;
    private LyricsQuery? _wanted;
    private Lyrics? _lyrics;
    private CancellationTokenSource? _fetch;
    private int _active = -1;
    private bool _live, _synced = true, _autoScroll = true;
    private double _size = 14, _currentSize = 18;

    public void Apply(bool preferSynced, LyricsTextSize size, bool autoScroll)
    {
        (double small, double large) = size switch
        {
            LyricsTextSize.Small => (12d, 15d),
            LyricsTextSize.Large => (16d, 22d),
            _ => (14d, 18d),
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
        RowDefinitions.Add(new() { Height = GridLength.Auto });
        RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) });

        var header = new Grid { ColumnSpacing = 8, Padding = new(0, 0, 0, 4) };
        header.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        AutomationProperties.SetAutomationId(_heading, "LyricsHeading");
        AutomationProperties.SetAutomationId(_caption, "LyricsCaption");
        _caption.VerticalAlignment = _heading.VerticalAlignment = VerticalAlignment.Center;
        SetColumn(_caption, 1);
        var back = new Button { Content = "Now playing", FontSize = 11, Padding = new(10, 2, 10, 2), MinHeight = 24 };
        AutomationProperties.SetAutomationId(back, "LyricsBack");
        back.Click += (_, _) => Closed?.Invoke();
        SetColumn(back, 2);
        header.Children.Add(_heading);
        header.Children.Add(_caption);
        header.Children.Add(back);
        Children.Add(header);

        _scroll.Content = _lines;
        _scroll.SizeChanged += (_, _) => Centre(animate: false);
        SetRow(_scroll, 1);
        Children.Add(_scroll);

        var notice = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 8 };
        _message.TextAlignment = TextAlignment.Center;
        _message.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetAutomationId(_message, "LyricsMessage");
        AutomationProperties.SetLiveSetting(_message, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        _retry.Click += (_, _) => Look(immediately: true);
        notice.Children.Add(_message);
        notice.Children.Add(_retry);
        SetRow(notice, 1);
        Children.Add(notice);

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

    public static bool Still { get; set; }

    public event Action? Closed;

    public void Attach(LyricsService service) => _service = service;

    public void Show(MediaSnapshot media)
    {
        _media = media;
        _heading.Text = media.Artist.Length > 0 ? $"{media.Title} · {media.Artist}" : media.Title;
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
            var text = Text(_size, Timed ? 0.4 : 0.85);
            text.Text = line.Text.Length > 0 ? line.Text : Timed ? "♪" : " ";
            text.TextWrapping = TextWrapping.Wrap;
            text.TextTrimming = TextTrimming.None;
            text.TextAlignment = TextAlignment.Center;
            if (!Still)
                text.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromMilliseconds(180) };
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
            Mark(_active, false);
            _active = active;
            Mark(_active, true);
            Centre(animate: !force);
        }
        if (_media.State == PlaybackState.Playing && Lrc.UntilNext(lyrics.Lines, position, _media.Rate) is { } wait)
        {
            _next.Interval = wait + TimeSpan.FromMilliseconds(15); // never just short of the line
            _next.Start();
        }
    }

    private void Mark(int index, bool current)
    {
        if (index < 0 || index >= _lines.Children.Count)
            return;
        var line = (TextBlock)_lines.Children[index];
        line.FontSize = current ? _currentSize : _size;
        line.FontWeight = current ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        line.Opacity = current ? 1 : 0.4;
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
