using System.Diagnostics;
using Island.Core.Animation;
using Island.Core.Layout;
using Island.Core.Settings;
using Island.Core.State;
using Island.Platform.Windows.Input;
using Island.Platform.Windows.Windowing;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VirtualKey = global::Windows.System.VirtualKey;

namespace Island.App.Island;

/// <summary>Draws the island. When it opens and closes is decided by <see cref="IslandController"/>.</summary>
public sealed partial class IslandWindow : Window
{
    private readonly ILogger<IslandWindow> _logger;
    private readonly IslandWindowInterop _window;
    private readonly IslandController _controller;
    private readonly IslandAnimator _animator = new();
    private readonly GlobalHotkey _hotkey;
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
        _controller.StateChanged += OnStateChanged;

        _hotkey = new GlobalHotkey(_window.Handle, 'I');
        _hotkey.Pressed += OnHotkey;
        if (!_hotkey.Registered)
            _logger.LogWarning("Ctrl+Alt+I is in use by another program; keyboard toggle is off");

        // Render the content once, invisibly, so the first opening does not pay for it.
        Details.Loaded += (_, _) =>
        {
            Details.Opacity = 0.01;
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => Details.Opacity = _animator.ContentOpacity);
        };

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
            _hotkey.Dispose();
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
        Apply();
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

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        // Buttons mark their own presses handled, so this is only the island's background.
        if (e.GetCurrentPoint(Pill).Properties.IsLeftButtonPressed)
            _controller.Send(IslandInput.TogglePin);
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape)
            return;
        _controller.Send(IslandInput.Dismiss);
        e.Handled = true;
    }

    private void OnHotkey()
    {
        _controller.Toggle();
        if (!_controller.Expanded)
            return;

        _window.TakeFocus();
        QuitButton.Focus(FocusState.Keyboard);
    }

    private void OnQuit(object sender, RoutedEventArgs e) => Close();

    /// <summary>Only an open, unpinned island needs watching. Pinned and collapsed ones never poll.</summary>
    private void OnStateChanged(IslandState state)
    {
        _logger.LogInformation("state={State}", state);
        if (state is IslandState.Expanded or IslandState.ClosePending)
            _pointerWatch.Start();
        else
            _pointerWatch.Stop();
    }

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
        bool reduced = _settings.ReduceMotion || !MotionPreference.AnimationsEnabled;
        _animator.SetTarget(expanded, reduced);
        Details.IsHitTestVisible = expanded;
        if (!expanded)
            _window.ReturnFocus();

        if (!_animating)
        {
            _animating = true;
            _frames = 0;
            _lastFrame = _longestGap = 0;
            _clock.Restart();
            CompositionTarget.Rendering += OnFrame; // subscribed only while moving
        }
        Apply();
        UpdateRegion();
    }

    private void OnFrame(object? sender, object e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double delta = now - _lastFrame;
        _lastFrame = now;
        if (_frames++ > 0)
            _longestGap = Math.Max(_longestGap, delta);

        _animator.Advance(delta);
        Apply();

        if (!_animator.IsSettled)
            return;

        CompositionTarget.Rendering -= OnFrame;
        _animating = false;
        UpdateRegion();
        _logger.LogInformation("animation to {Target}: {Frames} frames in {Ms:F0} ms, longest gap {Gap:F1} ms",
            _controller.Expanded ? 1 : 0, _frames, now * 1000, _longestGap * 1000);
    }

    private void Apply()
    {
        var shape = IslandLayout.Shape(_settings.Mode, _animator.Progress);
        Pill.Width = shape.Width;
        Pill.Height = shape.Height;
        Pill.Margin = new Thickness(0, shape.TopGap, 0, 0);
        Pill.CornerRadius = new CornerRadius(shape.TopRadius, shape.TopRadius, shape.BottomRadius, shape.BottomRadius);
        Details.Opacity = _animator.ContentOpacity;
    }
}
