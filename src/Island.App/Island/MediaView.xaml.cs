using Island.Core.Media;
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
    }

    /// <summary>True while the thumb is being dragged.</summary>
    public bool IsSeeking { get; private set; }

    public Control DefaultFocus => PlayPause;

    public void Attach(IMediaSessionService service) => _service = service;

    public void Show(MediaSnapshot media)
    {
        _media = media;
        TitleText.Text = media.Title.Length > 0 ? media.Title : "Unknown title";
        ArtistText.Text = media.Artist.Length > 0 ? media.Artist : media.Album.Length > 0 ? media.Album : media.SourceName;
        ToolTipService.SetToolTip(TitleText, TitleText.Text);
        StatusText.Text = $"{media.State} · {media.SourceName}";
        _artwork.Show(media.Artwork);

        bool playing = media.State == PlaybackState.Playing;
        PlayPauseIcon.Glyph = playing ? "\uE769" : "\uE768";
        AutomationProperties.SetName(PlayPause, playing ? "Pause" : "Play");
        PlayPause.IsEnabled = media.Can(playing ? MediaControls.Pause : MediaControls.Play);
        Next.IsEnabled = media.Can(MediaControls.Next);
        Previous.IsEnabled = media.Can(MediaControls.Previous);

        Timeline.Visibility = media.Duration > TimeSpan.Zero ? Visibility.Visible : Visibility.Collapsed;
        Seek.IsEnabled = media.Can(MediaControls.Seek);
        DurationText.Text = MediaRules.Time(media.Duration);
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
            IsSeeking = false;
        ShowPosition();
        UpdateClock();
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
        ElapsedText.Text = MediaRules.Time(position);
        _writing = true;
        Seek.Value = position.TotalSeconds;
        _writing = false;
    }

    private void OnSeekChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_writing)
            return;
        var target = TimeSpan.FromSeconds(e.NewValue);
        ElapsedText.Text = MediaRules.Time(target);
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
