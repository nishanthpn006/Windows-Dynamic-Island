using System.Runtime.InteropServices.WindowsRuntime;
using Island.Core.Controls;
using Island.Core.Media;
using Island.Platform.Windows.Controls;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Color = global::Windows.UI.Color;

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
    private bool _turning;
    private byte[]? _tinted;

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
    }

    /// <summary>True while a thumb is being dragged.</summary>
    public bool IsSeeking { get; private set; }

    public bool IsDragging => IsSeeking || _turning;

    public Control DefaultFocus => PlayPause;

    public void Attach(IMediaSessionService service) => _service = service;

    internal void Attach(AudioService audio)
    {
        _audio = audio;
        audio.Changed += ShowVolume;
        ShowVolume();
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
        ShowTint(media.Artwork);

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

    /// <summary>The average color of the artwork, fading out across the panel.</summary>
    private async void ShowTint(byte[]? bytes)
    {
        if (ReferenceEquals(bytes, _tinted))
            return;
        _tinted = bytes;
        Tint.Background = null;
        if (bytes is null)
            return;
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes.AsBuffer());
            stream.Seek(0);
            var decoder = await BitmapDecoder.CreateAsync(stream);
            var one = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
                new BitmapTransform { ScaledWidth = 1, ScaledHeight = 1, InterpolationMode = BitmapInterpolationMode.Fant },
                ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            var p = one.DetachPixelData();
            if (!ReferenceEquals(bytes, _tinted))
                return;
            var brush = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) };
            brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0x70, p[2], p[1], p[0]), Offset = 0 });
            brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0x14, p[2], p[1], p[0]), Offset = 1 });
            Tint.Background = brush;
        }
        catch (Exception) // not a picture: no tint
        {
        }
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
