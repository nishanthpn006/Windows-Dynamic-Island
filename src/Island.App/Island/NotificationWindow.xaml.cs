using System.Numerics;
using Island.Core.Display;
using Island.Core.Notifications;
using Island.Core.Settings;
using Island.Platform.Windows.Input;
using Island.Platform.Windows.Windowing;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Island.App.Island;

/// <summary>
/// Shows the notification the queue is on in a small pill of its own, at the top centre, below the island when that is open. It never
/// takes part in what the island does: it does not open it, keep it open, or close it, and the island does
/// not move or resize it. The queue stays the one place notifications come from and are timed.
/// </summary>
public sealed partial class NotificationWindow : Window
{
    private const double PillWidth = 400, PillHeight = 76, Margin = 16;
    private static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(180);

    private readonly IslandWindowInterop _window;
    private readonly NotificationQueue _queue;
    private readonly Func<DisplayInfo?> _display;
    private readonly Func<double> _clearance; // how far down the island leaves room, in DIPs
    private readonly DispatcherQueueTimer _gone;
    private IslandSettings _settings = new();
    private uint? _shown;
    private bool _visible, _suppressed, _hovered;

    public event Action<NotificationItem>? OpenRequested;

    public NotificationWindow(NotificationQueue queue, Func<DisplayInfo?> display, Func<double> clearance)
    {
        (_queue, _display, _clearance) = (queue, display, clearance);
        InitializeComponent();
        Title = "Island notification";
        _window = new IslandWindowInterop(this);
        _window.DisplayChanged += () =>
        {
            if (_visible)
                Place();
        };
        Stage.SizeChanged += (_, e) => Stage.CenterPoint = new Vector3((float)e.NewSize.Width / 2, (float)e.NewSize.Height / 2, 0);
        Card.DismissRequested += _queue.Dismiss;
        Card.OpenRequested += item => OpenRequested?.Invoke(item);
        Pill.PointerEntered += (_, _) => Hover(true);
        Pill.PointerExited += (_, _) => Hover(false);

        // Hides the window once the pill has finished fading out. Nothing else is ever timed here.
        _gone = DispatcherQueue.CreateTimer();
        _gone.IsRepeating = false;
        _gone.Tick += (_, _) => Hide();
        Closed += (_, _) =>
        {
            _gone.Stop();
            Hover(false);
        };
    }

    private bool ReducedMotion => _settings.ReduceMotion || !MotionPreference.AnimationsEnabled;

    /// <summary>The theme, previews and motion settings changed.</summary>
    public void Apply(IslandSettings settings)
    {
        _settings = settings;
        var surface = IslandThemes.Apply(settings.Theme);
        surface.Opacity = settings.OpacityPercent / 100.0;
        Pill.Background = surface;
        LayerOne.Background = LayerTwo.Background = surface;
        if (_queue.Current is { } item)
            Card.Show(item, settings.NotificationPreviews);
    }

    /// <summary>The queue changed: a notification arrived, was dismissed, or timed out.</summary>
    public void Update()
    {
        var item = _queue.Current;
        int waiting = Math.Min(_queue.Waiting, 2);
        LayerOne.Opacity = waiting >= 1 ? 0.5 : 0;
        LayerTwo.Opacity = waiting >= 2 ? 0.28 : 0;

        if (item is null)
        {
            if (_shown is not null)
                Leave();
            return;
        }

        Card.Show(item, _settings.NotificationPreviews);
        if (_shown == item.Id)
            return; // an update of what is already there
        _shown = item.Id;
        if (_visible)
        {
            _gone.Stop(); // it was on its way out, and something else arrived
            Ease(1, 1);
        }
        else
        {
            _visible = true;
            Place();
            Jump(0, 0.94f);
            if (!_suppressed)
                _window.Show();
            DispatcherQueue.TryEnqueue(() => Ease(1, 1));
        }
        Card.Countdown(_queue.Duration, !ReducedMotion);
    }

    /// <summary>Fullscreen or hidden from the tray: the pill waits, still timed by the queue.</summary>
    public void Suppress(bool suppressed)
    {
        if (suppressed == _suppressed)
            return;
        _suppressed = suppressed;
        if (suppressed)
            _window.Hide();
        else if (_visible)
        {
            Place();
            _window.Show();
        }
    }

    /// <summary>Back above other windows after one took the top, without taking the keyboard.</summary>
    public void KeepOnTop()
    {
        if (_visible && !_suppressed)
            _window.Raise();
    }

    private void Leave()
    {
        _shown = null;
        Ease(0, 0.96f);
        _gone.Interval = ReducedMotion ? TimeSpan.FromMilliseconds(1) : Fade + TimeSpan.FromMilliseconds(40);
        _gone.Start();
    }

    private void Hide()
    {
        if (_shown is not null)
            return; // another one came in meanwhile
        _visible = false;
        Hover(false);
        _window.Hide();
    }

    /// <summary>The pointer on the pill keeps it there; the full time starts again when it leaves.</summary>
    private void Hover(bool hovered)
    {
        if (hovered == _hovered)
            return;
        _hovered = hovered;
        _queue.Hold(hovered);
        if (hovered)
            Card.StopCountdown();
        else if (_shown is not null)
            Card.Countdown(_queue.Duration, !ReducedMotion);
    }

    /// <summary>The island opened or closed: the pill moves out of its way, or back up.</summary>
    public void Reposition()
    {
        if (_visible)
            Place();
    }

    private void Place()
    {
        if (_display() is not { } display)
            return;
        var target = NotificationPlacement.TopCentre(display, PillWidth, PillHeight, Math.Max(Margin, _clearance()));
        _window.SetBounds(target);
        // Crossing to a monitor with another scale makes Windows resize the window; put it back.
        if (_window.Bounds != target)
            _window.SetBounds(target);
    }

    /// <summary>Sets the look at once, without animating to it.</summary>
    private void Jump(float opacity, float scale)
    {
        Stage.OpacityTransition = null;
        Stage.ScaleTransition = null;
        Stage.Opacity = opacity;
        Stage.Scale = new Vector3(scale, scale, 1);
    }

    private void Ease(float opacity, float scale)
    {
        if (ReducedMotion)
        {
            Jump(opacity, scale);
            return;
        }
        Stage.OpacityTransition ??= new ScalarTransition { Duration = Fade };
        Stage.ScaleTransition ??= new Vector3Transition { Duration = Fade };
        Stage.Opacity = opacity;
        Stage.Scale = new Vector3(scale, scale, 1);
    }
}
