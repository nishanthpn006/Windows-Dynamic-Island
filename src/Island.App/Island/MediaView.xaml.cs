using Island.Core.Controls;
using Island.Core.Media;
using Island.Core.Settings;
using Island.Platform.Windows.Controls;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace Island.App.Island;

/// <summary>Now Playing. Shows what Windows reports; a click only asks, and the answer redraws it.</summary>
public sealed partial class MediaView : UserControl
{
    private readonly ImageBytes _artwork;
    private readonly DispatcherQueueTimer _clock;
    private IMediaSessionService? _service;
    private MediaSnapshot? _media;
    private bool _writing, _sending, _live;
    private TimeSpan? _seekTarget;
    private AudioService? _audio;
    private bool _turning, _showLyrics, _progress = true;
    private readonly LyricsPanel _lyrics = new() { Margin = new(8), Visibility = Visibility.Collapsed };

    public MediaView()
    {
        InitializeComponent();
        _artwork = new ImageBytes(Artwork, 192);
        _clock = DispatcherQueue.CreateTimer();
        _clock.Interval = TimeSpan.FromMilliseconds(500);
        _clock.Tick += (_, _) => ShowPosition();

        // The slider handles these itself, so ask to hear them anyway.
        Seek.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => IsSeeking = true), true);
        var release = new PointerEventHandler((_, _) => FinishSeek());
        Seek.AddHandler(PointerReleasedEvent, release, true);
        Seek.AddHandler(PointerCaptureLostEvent, release, true);

        Volume.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => _turning = true), true);
        var letGo = new PointerEventHandler((_, _) => _turning = false);
        Volume.AddHandler(PointerReleasedEvent, letGo, true);
        Volume.AddHandler(PointerCaptureLostEvent, letGo, true);

        Root.Children.Add(_lyrics);
        _lyrics.Closed += () => ShowLyrics(false);
        _lyrics.PlayPause += () => OnPlayPause(this, new RoutedEventArgs());
        _lyrics.Next += () => Send(MediaCommand.Next);
    }

    /// <summary>True while a thumb is being dragged.</summary>
    public bool IsSeeking { get; private set; }

    public bool IsDragging => IsSeeking || _turning;

    public bool ShowingLyrics => _showLyrics;

    /// <summary>The lyrics opened or closed; they need their own size.</summary>
    public event Action? LayoutChanged;

    public void CloseLyrics()
    {
        if (_showLyrics)
            ShowLyrics(false);
    }

    public Control DefaultFocus => PlayPause;

    internal void Attach(LyricsService lyrics) => _lyrics.Attach(lyrics);

    public void Attach(IMediaSessionService service) => _service = service;

    internal void Attach(AudioService audio)
    {
        _audio = audio;
        audio.Changed += ShowVolume;
        ShowVolume();
    }

    /// <summary>Which parts are shown, and how lyrics look.</summary>
    public void Apply(IslandSettings settings)
    {
        _progress = settings.ShowProgress;
        ArtworkFrame.Visibility = settings.ShowArtwork ? Visibility.Visible : Visibility.Collapsed;
        Transport.Visibility = settings.ShowPlaybackControls ? Visibility.Visible : Visibility.Collapsed;
        LyricsButton.Visibility = settings.LyricsEnabled ? Visibility.Visible : Visibility.Collapsed;
        _lyrics.Apply(settings.LyricsPreferSynced, settings.LyricsTextSize, settings.LyricsAutoScroll);
        _lyrics.Parts(settings.ShowArtwork, settings.ShowPlaybackControls, settings.ShowProgress);
        if (!settings.LyricsEnabled && _showLyrics)
            ShowLyrics(false);
        if (_media is not null)
            Show(_media);
    }

    public void AllowVolume(bool allowed) => VolumeRow.Visibility = allowed ? Visibility.Visible : Visibility.Collapsed;

    public void Show(MediaSnapshot media)
    {
        _media = media;
        TitleText.Text = media.Title.Length > 0 ? media.Title : "Unknown title";
        ArtistText.Text = media.Artist.Length > 0 ? media.Artist : media.Album.Length > 0 ? media.Album : media.SourceName;
        ToolTipService.SetToolTip(TitleText, TitleText.Text);
        StatusText.Text = $"{media.State} · {media.SourceName}";
        _artwork.Show(media.Artwork);
        _lyrics.Show(media);
        _lyrics.ShowArtwork(media.Artwork);

        bool playing = media.State == PlaybackState.Playing;
        PlayPauseIcon.Glyph = playing ? "\uF8AE" : "\uF5B0";
        AutomationProperties.SetName(PlayPause, playing ? "Pause" : "Play");
        PlayPause.IsEnabled = media.Can(playing ? MediaControls.Pause : MediaControls.Play);
        Next.IsEnabled = media.Can(MediaControls.Next);
        Previous.IsEnabled = media.Can(MediaControls.Previous);

        var timeline = _progress && media.Duration > TimeSpan.Zero ? Visibility.Visible : Visibility.Collapsed;
        Seek.Visibility = ElapsedText.Visibility = DurationText.Visibility = timeline;
        Seek.IsEnabled = media.Can(MediaControls.Seek);
        _writing = true;
        Seek.Maximum = Math.Max(1, media.Duration.TotalSeconds);
        _writing = false;
        ShowPosition();
        UpdateClock();
    }

    /// <summary>Progress moves only while someone can see it.</summary>
    public void SetLive(bool live)
    {
        _live = live;
        if (!live)
            IsSeeking = _turning = false;
        ShowPosition();
        UpdateClock();
        _lyrics.SetLive(live && _showLyrics);
    }

    private void OnLyrics(object sender, RoutedEventArgs e) => ShowLyrics(true);

    private void ShowLyrics(bool show)
    {
        _showLyrics = show;
        Playing.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        _lyrics.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        _lyrics.SetLive(_live && show);
        ShowPosition();
        LayoutChanged?.Invoke();
        if (!show)
            LyricsButton.Focus(FocusState.Programmatic);
    }

    private void ShowVolume()
    {
        var state = _audio?.Current;
        Volume.IsEnabled = state is not null;
        _writing = true;
        if (!_turning)
            Volume.Value = state?.Volume ?? 0;
        _writing = false;
    }

    private void OnVolumeChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_writing)
            _audio?.SetVolume(Percent.From(e.NewValue));
    }

    private void UpdateClock()
    {
        if (_live && _media?.State == PlaybackState.Playing && _media.Duration > TimeSpan.Zero)
            _clock.Start();
        else
            _clock.Stop();
    }

    private void ShowPosition()
    {
        if (_media is null || IsSeeking)
            return;
        var position = _media.PositionNow(DateTimeOffset.UtcNow);
        _lyrics.ShowProgress(_media.Duration > TimeSpan.Zero ? position / _media.Duration : 0);
        ElapsedText.Text = MediaRules.Time(position);
        ShowRemaining(position);
        _writing = true;
        Seek.Value = position.TotalSeconds;
        _writing = false;
    }

    private void ShowRemaining(TimeSpan position)
    {
        var left = (_media?.Duration ?? TimeSpan.Zero) - position;
        DurationText.Text = "-" + MediaRules.Time(left > TimeSpan.Zero ? left : TimeSpan.Zero);
    }

    private void OnSeekChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_writing)
            return;
        var target = TimeSpan.FromSeconds(e.NewValue);
        ElapsedText.Text = MediaRules.Time(target);
        ShowRemaining(target);
        if (!IsSeeking) // the keyboard moves in steps, with no release to wait for
            SeekTo(target);
    }

    private void FinishSeek()
    {
        if (!IsSeeking)
            return;
        IsSeeking = false;
        SeekTo(TimeSpan.FromSeconds(Seek.Value));
    }

    /// <summary>One seek in flight; of those asked for meanwhile only the last is sent.</summary>
    private async void SeekTo(TimeSpan target)
    {
        bool busy = _seekTarget is not null;
        _seekTarget = target;
        if (busy || _service is null)
            return;

        TimeSpan sent;
        do
        {
            sent = _seekTarget.Value;
            await _service.SeekAsync(sent);
        }
        while (_seekTarget != sent);
        _seekTarget = null;
    }

    private void OnPlayPause(object sender, RoutedEventArgs e) =>
        Send(_media?.State == PlaybackState.Playing ? MediaCommand.Pause : MediaCommand.Play);

    private void OnNext(object sender, RoutedEventArgs e) => Send(MediaCommand.Next);

    private void OnPrevious(object sender, RoutedEventArgs e) => Send(MediaCommand.Previous);

    /// <summary>Presses that arrive before the last one has been delivered are dropped.</summary>
    private async void Send(MediaCommand command)
    {
        if (_sending || _service is null)
            return;
        _sending = true;
        try
        {
            await _service.SendAsync(command);
        }
        finally
        {
            _sending = false;
        }
    }
}
