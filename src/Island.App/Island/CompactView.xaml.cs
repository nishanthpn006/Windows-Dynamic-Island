using Island.Core;
using Island.Core.Media;
using Island.Core.Notifications;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Island.App.Island;

/// <summary>What the closed island shows: nothing, the track, or who sent a notification.</summary>
public sealed partial class CompactView : UserControl
{
    private readonly ImageBytes _artwork;
    // A few steps a second. A continuous animation redraws at the display rate and cost a third of a core.
    private static readonly double[] Heights = [0.35, 0.9, 0.55, 1, 0.45, 0.75, 0.3, 0.85];
    private readonly DispatcherQueueTimer _bounce;
    private int _step;
    private bool _media, _lowBattery, _recording;

    public CompactView()
    {
        InitializeComponent();
        _artwork = new ImageBytes(Artwork, 48);
        _bounce = DispatcherQueue.CreateTimer();
        _bounce.Interval = TimeSpan.FromMilliseconds(150);
        _bounce.Tick += (_, _) => Step();
    }

    public void Show(IslandContent content, MediaSnapshot? media, NotificationItem? notification)
    {
        bool isMedia = content == IslandContent.Media;
        ArtworkFrame.Visibility = content == IslandContent.Idle ? Visibility.Collapsed : Visibility.Visible;
        Glyph.Glyph = isMedia ? "\uE8D6" : "\uEA8F";
        _media = isMedia;
        ShowRight();
        _artwork.Show(isMedia ? media?.Artwork : notification?.Icon);
        Label.Text = content == IslandContent.Notification ? notification?.AppName ?? "" : "";
    }

    /// <summary>What an otherwise empty pill shows. Null hides each part.</summary>
    public void ShowIdle(string? time, string? lowBattery)
    {
        Clock.Text = time ?? "";
        _lowBattery = lowBattery is not null;
        LowBatteryText.Text = lowBattery ?? "";
        ShowRight();
    }

    /// <summary>Null when not recording.</summary>
    public void ShowRecording(string? elapsed)
    {
        _recording = elapsed is not null;
        RecordingText.Text = elapsed ?? "";
        ShowRight();
    }

    // One thing at a time at the right end; that a recording is running matters most.
    private void ShowRight()
    {
        Recording.Visibility = _recording ? Visibility.Visible : Visibility.Collapsed;
        Bars.Visibility = _media && !_recording ? Visibility.Visible : Visibility.Collapsed;
        LowBattery.Visibility = _lowBattery && !_recording ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Fades the clock in or out; it is invisible unless pointed at.</summary>
    public void RevealClock(bool shown, bool animate)
    {
        Clock.OpacityTransition = animate ? new ScalarTransition { Duration = TimeSpan.FromMilliseconds(160) } : null;
        Clock.Opacity = shown ? 1 : 0;
    }

    public void SetBouncing(bool bouncing)
    {
        if (bouncing == _bounce.IsRunning)
            return;
        if (bouncing)
        {
            _bounce.Start();
        }
        else
        {
            _bounce.Stop();
            (Bar1.ScaleY, Bar2.ScaleY, Bar3.ScaleY) = (0.5, 0.8, 0.6); // at rest
        }
    }

    private void Step()
    {
        _step++;
        Bar1.ScaleY = Heights[_step % Heights.Length];
        Bar2.ScaleY = Heights[(_step + 3) % Heights.Length];
        Bar3.ScaleY = Heights[(_step + 5) % Heights.Length];
    }
}
