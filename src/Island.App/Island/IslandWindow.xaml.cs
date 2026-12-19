using System.Diagnostics;
using Island.Core.Animation;
using Island.Core.Layout;
using Island.Core.Settings;
using Island.Core.State;
using Island.Platform.Windows.Windowing;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Island.App.Island;

/// <summary>Draws the island. When it opens and closes is decided by <see cref="IslandController"/>.</summary>
public sealed partial class IslandWindow : Window
{
    private readonly ILogger<IslandWindow> _logger;
    private readonly IslandWindowInterop _window;
    private readonly IslandController _controller;
    private readonly Spring _spring = new();
    private readonly Stopwatch _clock = new();
    private IslandSettings _settings;
    private readonly DispatcherQueueTimer _pointerWatch;
    private double _lastFrame, _longestGap;
    private int _frames;
    private bool _animating;

    public IslandWindow(ILogger<IslandWindow> logger, SettingsStore store)
    {
        _logger = logger;
        _settings = store.Load();
        InitializeComponent();
        _window = new IslandWindowInterop(this);
        _window.DisplayChanged += () =>
        {
            Position();
            UpdateRegion();
        };
        var scheduler = new DispatcherDelayScheduler(DispatcherQueue);
        _controller = new IslandController(scheduler);
        _controller.ExpandedChanged += OnExpandedChanged;

        // XAML can miss the exit when the pointer leaves quickly, so check while open. Stopped otherwise.
        _pointerWatch = DispatcherQueue.CreateTimer();
        _pointerWatch.Interval = TimeSpan.FromMilliseconds(250);
        _pointerWatch.Tick += (_, _) => CheckPointer();

        Action<IslandSettings> changed = settings => DispatcherQueue.TryEnqueue(() => ApplySettings(settings));
        store.Changed += changed;

        // Nothing may run against the window once it is gone: a late tick crashes the process on exit.
        Closed += (_, _) =>
        {
            store.Changed -= changed;
            _pointerWatch.Stop();
            scheduler.Cancel();
            CompositionTarget.Rendering -= OnFrame;
        };

        ApplySettings(_settings);
    }

    public void ShowIsland()
    {
        Position();
        UpdateRegion();
        _window.Show();
        _logger.LogInformation("shown hwnd={Handle} scale={Scale}", _window.Handle, _window.Scale);
    }

    private void ApplySettings(IslandSettings settings)
    {
        _settings = settings;
        Pill.Background = new SolidColorBrush(IslandThemes.Background(settings.Theme));
        Apply(_spring.Value);
        if (_window.Bounds.Width > 0)
            UpdateRegion();
        _logger.LogInformation("settings mode={Mode} theme={Theme}", settings.Mode, settings.Theme);
    }

    private void Position()
    {
        var screen = IslandWindowInterop.PrimaryDisplayBounds;
        int width = (int)Math.Round(IslandLayout.WindowWidth * _window.Scale);
        int height = (int)Math.Round(IslandLayout.WindowHeight * _window.Scale);
        _window.SetBounds(new PixelRect(screen.X + (screen.Width - width) / 2, screen.Y, width, height));
        _logger.LogInformation("positioned {Bounds}", _window.Bounds);
    }

    /// <summary>Full size while open or moving, so nothing is clipped mid-transition.</summary>
    private PixelRect CurrentRegion() => IslandLayout.Region(
        IslandLayout.Shape(_settings.Mode, _controller.Expanded || _animating ? 1 : 0), _window.Bounds, _window.Scale);

    private void UpdateRegion() => _window.SetInteractiveRegion(CurrentRegion());

    private void OnPointerOver(object sender, PointerRoutedEventArgs e) => _controller.Send(IslandInput.PointerEntered);

    private void OnPointerExited(object sender, PointerRoutedEventArgs e) => _controller.Send(IslandInput.PointerExited);

    private void OnQuit(object sender, RoutedEventArgs e) => Close();

    private void CheckPointer()
    {
        if (IslandWindowInterop.CursorPosition is not var (x, y))
            return;

        var region = CurrentRegion().Offset(_window.Bounds.X, _window.Bounds.Y);
        _controller.ReportPointer(region.Contains(x, y));
    }

    private void OnExpandedChanged(bool expanded)
    {
        _logger.LogInformation("expanded={Expanded}", expanded);
        _spring.Target = expanded ? 1 : 0;
        Details.IsHitTestVisible = expanded;
        if (expanded)
            _pointerWatch.Start();
        else
            _pointerWatch.Stop();

        if (!_animating)
        {
            _animating = true;
            _frames = 0;
            _lastFrame = _longestGap = 0;
            _clock.Restart();
            CompositionTarget.Rendering += OnFrame; // subscribed only while moving
        }
        UpdateRegion();
    }

    private void OnFrame(object? sender, object e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double delta = now - _lastFrame;
        _lastFrame = now;
        if (_frames++ > 0)
            _longestGap = Math.Max(_longestGap, delta);

        _spring.Advance(delta);
        Apply(_spring.Value);

        if (!_spring.IsSettled)
            return;

        CompositionTarget.Rendering -= OnFrame;
        _animating = false;
        UpdateRegion();
        _logger.LogInformation("animation to {Target}: {Frames} frames in {Ms:F0} ms, longest gap {Gap:F1} ms",
            _spring.Target, _frames, now * 1000, _longestGap * 1000);
    }

    private void Apply(double progress)
    {
        var shape = IslandLayout.Shape(_settings.Mode, progress);
        Pill.Width = shape.Width;
        Pill.Height = shape.Height;
        Pill.Margin = new Thickness(0, shape.TopGap, 0, 0);
        Pill.CornerRadius = new CornerRadius(shape.TopRadius, shape.TopRadius, shape.BottomRadius, shape.BottomRadius);
        Details.Opacity = Math.Clamp((progress - 0.5) * 2, 0, 1);
    }
}
