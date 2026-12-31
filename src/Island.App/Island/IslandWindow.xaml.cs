using Island.Core.Notes;
using Island.Core.Weather;
using System.Diagnostics;
using Island.Core;
using Island.Core.Links;
using Island.Core.Media;
using Island.Core.Notifications;
using Island.Platform.Windows.Notifications;
using Island.Core.Animation;
using Island.Core.Display;
using Island.Core.Layout;
using Island.Core.Settings;
using Island.Core.State;
using Island.Platform.Windows.Controls;
using Island.Platform.Windows.Display;
using Island.Platform.Windows.Fullscreen;
using Island.Platform.Windows.Input;
using Island.Platform.Windows.Media;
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
    private GlobalHotkey? _hotkey;
    private char _hotkeyLetter;
    private readonly Pins _pins;
    private readonly string _data;
    private readonly DisplayService _displays;
    private readonly DisplayPlacement _placement = new();
    private readonly FullscreenMonitor _fullscreen;
    private readonly MediaSessionService _media;
    private readonly LyricsService _words;
    private readonly INotificationSource _source;
    private readonly NotificationQueue _notifications;
    private NotificationWindow? _floating;
    private NotificationWindow? _powerPill;
    private readonly NotificationActivation _activation;
    private uint? _announced;
    private readonly Coordinator _coordinator;
    private readonly ClipboardFeature _clipboard;
    private readonly ShelfFeature _shelf;
    private readonly SiteIcons _icons;
    private readonly AudioService _audio = new();
    private readonly AudioService _microphone = new(microphone: true);
    private readonly WidgetsFeature _widgets;
    private bool _picking;
    private readonly HoldSet _holds = new();
    private readonly SettingsStore _store;
    private bool _suppressed, _hiddenByUser;
    private readonly Stopwatch _clock = new();
    private IslandSettings _settings;
    private readonly DispatcherQueueTimer _pointerWatch;
    private double _lastFrame, _longestGap;
    private int _frames;
    private bool _animating, _shown, _dragProbe;
    private readonly Spring _height = new(unit: 200); // pixels
    private readonly Spring _width = new(unit: 200);

    public IslandWindow(ILogger<IslandWindow> logger, SettingsStore store, INotificationSource source, DataDirectory data)
    {
        _logger = logger;
        _settings = store.Load();
        _store = store;
        _source = source;
        InitializeComponent();
        _window = new IslandWindowInterop(this);
        _displays = new DisplayService(_window, DispatcherQueue);
        _displays.Changed += () =>
        {
            Position();
            UpdateRegion();
            _fullscreen!.Refresh();
        };
        _fullscreen = new FullscreenMonitor(() => DisplayPlacement.Choose(_displays.Displays, _settings));
        _fullscreen.ForegroundChanged += KeepOnTop;
        _fullscreen.FullscreenChanged += fullscreen =>
        {
            _logger.LogInformation("fullscreen={Fullscreen}", fullscreen);
            UpdateVisibility();
        };
        var scheduler = new DispatcherDelayScheduler(DispatcherQueue);
        _controller = new IslandController(scheduler);
        _controller.ExpandedChanged += OnExpandedChanged;
        _controller.StateChanged += OnStateChanged;

        _media = new MediaSessionService(DispatcherQueue, logger);
        _notifications = new NotificationQueue(new DispatcherDelayScheduler(DispatcherQueue));
        _activation = new NotificationActivation(id => AppLauncher.Start(id, logger));
        var mediaPeek = new DispatcherDelayScheduler(DispatcherQueue);
        _coordinator = new Coordinator(_controller, mediaPeek, PointerInside);
        Body.Attach(_media, _notifications);
        Body.QuitRequested += Quit;
        _clipboard = new ClipboardFeature(data.Path, logger, DispatcherQueue);
        Body.Clipboard.Attach(_clipboard);
        Body.Clipboard.TurnOnRequested += TurnOnClipboard;
        Body.HeightChanged += OnHeightChanged;
        HoldWhileTyping(Body.Clipboard.SearchBox);
        AttachNote(new NoteStore(data.Path));
        _shelf = new ShelfFeature(data.Path, logger);
        Body.Shelf.Attach(_shelf);
        Body.Shelf.AddRequested += PickFiles;
        _data = data.Path;
        var pins = _pins = new Pins(data.Path);
        _icons = new SiteIcons(data.Path);
        _words = new LyricsService(data.Path);
        Body.Attach(_words);
        Body.Websites.Attach(pins, _icons);
        Body.Websites.TypingRequested += () =>
        {
            _window.TakeFocus();
            Body.Websites.AddressBox.Focus(FocusState.Programmatic);
        };
        Body.Launcher.Attach(pins);
        Body.Launcher.AddRequested += PickApp;
        AttachCapture();
        HoldWhileTyping(Body.Websites.AddressBox);
        Body.Attach(_audio, _microphone, () => DisplayPlacement.Choose(_displays.Displays, _settings));
        Body.SettingsRequested += () => SettingsRequested?.Invoke();
        _widgets = new WidgetsFeature(data.Path, logger, DispatcherQueue);
        Body.Attach(_widgets);
        Body.NotificationOpenRequested += OpenNotification;
        _media.Changed += () =>
        {
            Body.Refresh(_settings); // first, so an opening island already holds the new content
            _coordinator.MediaChanged(_media.Current, _settings);
            ShowClosed();
        };
        _notifications.Changed += () =>
        {
            Body.Refresh(_settings); // the lists inside the island
            if (_floating is null && _notifications.Current is not null)
            {
                // Made when the first one arrives, so that a session without notifications never pays for it.
                _floating = new NotificationWindow(_notifications, () => DisplayPlacement.Choose(_displays.Displays, _settings),
                    () => _callPill is { Showing: true } pill ? pill.Bottom : IslandClearance());
                _floating.OpenRequested += OpenNotification;
                _floating.Apply(_settings);
                _floating.Suppress(_suppressed);
            }
            // A new notification takes the top centre: an open island closes and the pill appears there.
            uint? current = _notifications.Current?.Id;
            if (current is not null && current != _announced && _controller.Expanded)
                _controller.Send(IslandInput.Dismiss);
            _announced = current;
            _floating?.Update();
            _powerPill?.Reposition(); // it sits below a notification
        };
        WatchPower();
        source.Arrived += item =>
        {
            if (_settings.NotificationsEnabled && NotificationRules.Allows(item.AppName, _settings))
            {
                _calls.Announce(item);
                _notifications.Add(item);
            }
        };
        source.Removed += _notifications.Remove;
        logger.LogInformation("package identity={Identity}", source is not UnavailableNotificationSource);

        UseHotkey('I');

        // Render the content once, invisibly, so the first opening does not pay for it.
        Body.Warmup.Loaded += (_, _) =>
        {
            Body.Warmup.Opacity = 0.01;
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => Body.Warmup.Opacity = _animator.ContentOpacity);
        };

        // A closed island is not there to be pointed at, so Windows reports the mouse itself.
        _window.MouseMoved += OnMouseMoved;
        if (!_window.WatchMouse())
            _logger.LogWarning("Mouse input could not be watched; only Ctrl+Alt+I opens the island");

        // A backstop for a pointer moved without mouse input, such as by another program. Stopped when closed.
        _pointerWatch = DispatcherQueue.CreateTimer();
        _pointerWatch.Interval = TimeSpan.FromMilliseconds(250);
        _pointerWatch.Tick += (_, _) => CheckPointer();

        Action<IslandSettings> changed = settings => DispatcherQueue.TryEnqueue(() => ApplySettings(settings));
        store.Changed += changed;

        // Nothing may run against the window once it is gone: a late tick crashes the process on exit.
        Closed += (_, _) =>
        {
            store.Changed -= changed;
            _hotkey?.Dispose();
            _displays.Dispose();
            _fullscreen.Dispose();
            _window.MouseMoved -= OnMouseMoved;
            _pointerWatch.Stop();
            scheduler.Cancel();
            Body.Stop();
            mediaPeek.Cancel();
            source.Dispose();
            _recordingClock?.Stop();
            _recorder?.Dispose();
            _icons.Dispose();
            _clipboard.Dispose();
            _audio.Dispose();
            _microphone.Dispose();
            _widgets.Dispose();
            _notifications.Clear();
            _floating?.Close();
            _powerPill?.Close();
            StopCalls();
            _media.Dispose();
            _words.Dispose();
            CompositionTarget.Rendering -= OnFrame;
        };

        ApplySettings(_settings);
        WatchCalls();
    }

    private void OpenNotification(NotificationItem item)
    {
        if (!_activation.Open(item))
            return; // nothing to start: the card stays as it is
        if (_notifications.Current?.Id == item.Id)
            _notifications.Dismiss();
        if (_controller.Expanded)
            _controller.Send(IslandInput.Dismiss);
    }

    public void ShowIsland()
    {
        Position();
        UpdateRegion();
        _window.Show();
        _shown = true;
        _fullscreen.Refresh();
        _logger.LogInformation("shown hwnd={Handle} scale={Scale}", _window.Handle, _window.Scale);
    }

    private void ApplySettings(IslandSettings settings)
    {
        _settings = settings;
        var surface = IslandThemes.Apply(settings.Theme);
        surface.Opacity = settings.OpacityPercent / 100.0;
        Pill.Background = surface;
        double size = settings.SizePercent / 100.0;
        Pill.RenderTransformOrigin = new(0.5, 0);
        Pill.RenderTransform = new ScaleTransform { ScaleX = size, ScaleY = size };
        UseHotkey(settings.HotkeyLetter[0]);
        _pins.SiteLimit = settings.MaxPinnedSites;
        Body.Websites.Reload();
        foreach (var excluded in _notifications.Recent.Where(r => !NotificationRules.Allows(r.Item.AppName, settings)).ToList())
            _notifications.Remove(excluded.Item.Id);
        _floating?.Apply(settings);
        _powerPill?.Apply(settings with { NotificationPreviews = true });
        _callPill?.Apply(settings);
        RefreshBody();
        Apply();
        _controller.LeaveDelay = TimeSpan.FromMilliseconds(Math.Clamp(settings.LeaveDelayMilliseconds, 0, 2000));
        _notifications.Duration = TimeSpan.FromSeconds(settings.NotificationSeconds);
        if (!settings.NotificationsEnabled)
            _notifications.Clear();
        _media.SetEnabled(settings.MediaEnabled);
        _source.SetEnabled(settings.NotificationsEnabled);
        _widgets.Apply(settings.Widgets);
        _clipboard.Apply(settings);
        _shelf.Apply(settings);
        Body.QuickControls.Show(settings);
        Body.Clipboard.SetEnabled(settings.ClipboardEnabled);
        RefreshBody();
        ShowClosed();
        if (_shown)
        {
            Position();
            UpdateRegion();
            _fullscreen.Refresh();
            UpdateVisibility();
        }
        _logger.LogInformation("settings mode={Mode} theme={Theme}", settings.Mode, settings.Theme);
    }

    public bool HiddenByUser => _hiddenByUser;

    public void ClearClipboard() => _clipboard.Clear();

    public void ClearShelf() => _shelf.Shelf.Clear();

    public event Action? SettingsRequested;

    public Task<IReadOnlyList<Place>?> FindPlaces(string city) => _widgets.FindPlaces(city);

    /// <summary>The keyboard way in: Ctrl+Alt and the chosen letter.</summary>
    private void UseHotkey(char letter)
    {
        if (letter == _hotkeyLetter)
            return;
        _hotkey?.Dispose();
        _hotkeyLetter = letter;
        _hotkey = new GlobalHotkey(_window.Handle, letter);
        _hotkey.Pressed += OnHotkey;
        if (!_hotkey.Registered)
            _logger.LogWarning("Ctrl+Alt+{Key} is in use by another program; keyboard toggle is off", letter);
    }

    private void TurnOnClipboard()
    {
        try
        {
            _store.Save(_settings with { ClipboardEnabled = true });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(e, "Settings could not be saved");
        }
    }

    /// <summary>Saves shortly after typing pauses, and again on leaving the box or quitting.</summary>
    private void AttachNote(NoteStore notes)
    {
        var box = Body.NoteBox;
        HoldWhileTyping(box);
        ReleaseWhenIdle(box);
        if (notes.Load() is not { } saved)
        {
            _logger.LogError("The note could not be read; it is left as it is");
            (box.IsReadOnly, box.PlaceholderText) = (true, "Your note could not be opened. Restart the island.");
            return;
        }

        box.Text = saved;
        var pause = DispatcherQueue.CreateTimer();
        pause.Interval = TimeSpan.FromMilliseconds(500);
        pause.IsRepeating = false;

        void Save()
        {
            pause.Stop();
            if (box.Text == saved)
                return;
            try
            {
                notes.Save(box.Text);
                saved = box.Text;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(e, "The note could not be saved");
            }
        }

        pause.Tick += (_, _) => Save();
        box.TextChanged += (_, _) => { pause.Stop(); pause.Start(); };
        box.LostFocus += (_, _) => Save();
        Closed += (_, _) => Save();
    }

    /// <summary>A note is left and come back to: once the pointer is away and typing has stopped, let go.</summary>
    private void ReleaseWhenIdle(Microsoft.UI.Xaml.Controls.TextBox box)
    {
        var idle = DispatcherQueue.CreateTimer();
        idle.Interval = TimeSpan.FromSeconds(4);
        idle.Tick += (_, _) =>
        {
            if (PointerInside())
                return;
            idle.Stop();
            Release(HoldReason.Typing); // closing gives the keyboard back; a hotkey pin stays
        };

        void Restart()
        {
            idle.Stop();
            idle.Start();
        }

        box.GotFocus += (_, _) => Restart();
        box.LostFocus += (_, _) => idle.Stop();
        box.SelectionChanged += (_, _) => // typing and moving the cursor both land here
        {
            if (box.FocusState != FocusState.Unfocused)
            {
                Hold(HoldReason.Typing); // back to a box that never lost focus
                Restart();
            }
        };
        // TextBox marks its own presses handled.
        box.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) =>
        {
            Hold(HoldReason.Typing);
            Restart();
        }), true);
    }

    /// <summary>The island never takes the keyboard by itself; clicking a text box asks for it.</summary>
    private void HoldWhileTyping(Microsoft.UI.Xaml.Controls.TextBox box)
    {
        box.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) =>
        {
            _window.TakeFocus();
            box.Focus(FocusState.Pointer);
        }), true);
        box.GotFocus += (_, _) => Hold(HoldReason.Typing);
        box.LostFocus += (_, _) => Release(HoldReason.Typing);
        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated && !_picking)
                Release(HoldReason.Typing);
        };
    }

    public IReadOnlyList<DisplayInfo> Displays => _displays.Displays;

    /// <summary>The tray's Hide/Show.</summary>
    public void ToggleHidden()
    {
        _hiddenByUser = !_hiddenByUser;
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        bool hide = _hiddenByUser || (_fullscreen.IsFullscreen && _settings.HideInFullscreen);
        if (hide == _suppressed)
            return;

        _suppressed = hide;
        _floating?.Suppress(hide);
        _powerPill?.Suppress(hide);
        _callPill?.Suppress(hide);
        _logger.LogInformation("hidden={Hidden}", hide);
        if (hide)
        {
            _controller.Send(IslandInput.Suppress);
            // Nobody sees it close, so finish at once and come back collapsed.
            _animator.SetTarget(false, reducedMotion: true);
            _animator.Advance(1);
            Apply();
            UpdateRegion();
            _window.Hide();
        }
        else
        {
            _controller.Send(IslandInput.Restore);
            UpdateRegion();
            _window.Show();
        }
        Body.SetState(_controller.Expanded, _suppressed, ReducedMotion);
    }

    // Something once left the island behind another window; take the place back whenever it matters.
    private void KeepOnTop()
    {
        _floating?.KeepOnTop();
        _powerPill?.KeepOnTop();
        _callPill?.KeepOnTop();
        if (!_shown || _suppressed)
            return;
        if (!_window.IsTopmost)
            _logger.LogWarning("was no longer topmost; restoring");
        _window.Raise();
    }

    private bool ReducedMotion => _settings.ReduceMotion || !MotionPreference.AnimationsEnabled;

    /// <summary>A closed island appears or vanishes as what it has to indicate comes and goes.</summary>
    private void ShowClosed()
    {
        Apply();
        UpdateRegion();
    }

    private void RefreshBody()
    {
        Body.SetState(_controller.Expanded, _suppressed, ReducedMotion);
        Body.Refresh(_settings);
    }

    private void Position()
    {
        var target = _placement.Place(
            _displays.Displays, _settings, IslandLayout.WindowWidth, IslandLayout.WindowHeight);
        _window.SetBounds(target);
        // Crossing to a monitor with another scale makes Windows resize the window; put it back.
        if (_window.Bounds != target)
            _window.SetBounds(target);
        _logger.LogInformation("positioned {Bounds}", _window.Bounds);
    }

    /// <summary>Whether anything may be seen of a closed island.</summary>
    private bool ClosedButShown => Body.HasIndicator;

    /// <summary>Full size while open or moving, so nothing is clipped mid-transition. Else nothing at all.</summary>
    private PixelRect CurrentRegion() =>
        _controller.Expanded || _animating ? Region(1, _animating ? Math.Max(_height.Value, _height.Target) : Body.ExpandedHeight)
        : ClosedButShown || _dragProbe ? Region(0, Body.ExpandedHeight)
        : default;

    private PixelRect Region(double progress, double height, double? width = null) => IslandLayout.Region(
        IslandLayout.Shape(_settings.Mode, progress, height, _settings.CornerRadius, width ?? Body.ExpandedWidth), _window.Bounds, _window.Scale,
        _settings.SizePercent / 100.0);

    private void UpdateRegion() => _window.SetInteractiveRegion(CurrentRegion());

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
        Body.DefaultFocus.Focus(FocusState.Keyboard);
    }

    /// <summary>Only a hovered or open, unpinned island needs watching. Pinned and collapsed ones never poll.</summary>
    private void OnStateChanged(IslandState state)
    {
        _logger.LogInformation("state={State}", state);
        Body.SetPeeking(state == IslandState.Peeking);
        if (state is IslandState.Collapsed or IslandState.Hidden)
        {
            _holds.Clear();
        }
        if (state is IslandState.Expanded or IslandState.ClosePending)
            _pointerWatch.Start();
        else
            _pointerWatch.Stop();
    }

    private void CheckPointer()
    {
        // A thumb being dragged may wander outside. That needs a button down: a flag left set by a release
        // that never arrived must not stop the island from ever closing again.
        if (!(Body.IsSeeking && IslandWindowInterop.MouseButtonDown))
            _controller.ReportPointer(PointerInside());
    }

    private void OnMouseMoved()
    {
        if (_suppressed || !_shown || (!_settings.HoverToOpen && !_controller.Expanded))
            return;

        // A button held elsewhere is someone dragging a window or selecting text across the top of the
        // screen. Opening would cover Windows' own snap layouts, so only make room for a file to be dropped.
        bool dragging = !_controller.Expanded && IslandWindowInterop.MouseButtonDown;
        bool probe = dragging && PointerInside();
        if (probe != _dragProbe)
        {
            _dragProbe = probe;
            Apply();
            UpdateRegion();
        }
        if (!dragging)
            CheckPointer();
    }

    /// <summary>Over the open island, or over the place at the top of the screen where a closed one waits.</summary>
    private bool PointerInside()
    {
        if (IslandWindowInterop.CursorPosition is not var (x, y))
            return false;

        // Not the drawn region: that is empty while closed, and still large while closing.
        var area = _controller.Expanded ? Region(1, _animating ? Math.Max(_height.Value, _height.Target) : Body.ExpandedHeight,
                _animating ? Math.Max(_width.Value, _width.Target) : Body.ExpandedWidth)
            : IslandLayout.HoverArea(_settings.Mode, _window.Bounds, _window.Scale, _settings.HoverPercent,
                _settings.SizePercent / 100.0);
        return area.Offset(_window.Bounds.X, _window.Bounds.Y).Contains(x, y);
    }

    private void OnExpandedChanged(bool expanded)
    {
        if (expanded)
            IslandThemes.Apply(_settings.Theme); // Windows' transparency effects may have been switched
        _logger.LogInformation("expanded={Expanded}", expanded);
        bool reduced = ReducedMotion;
        if (expanded && !_animating)
        {
            _height.Snap(Body.ExpandedHeight);
            _width.Snap(Body.ExpandedWidth);
        }
        _callPill?.Place();
        _floating?.Reposition();
        _powerPill?.Reposition();
        _animator.SetTarget(expanded, reduced);
        Body.SetState(expanded, _suppressed, reduced);
        if (expanded)
            KeepOnTop();
        else
            _window.ReturnFocus();

        StartFrames();
        Apply();
        UpdateRegion();
    }

    private void StartFrames()
    {
        if (_animating)
            return;
        _animating = true;
        _frames = 0;
        _lastFrame = _longestGap = 0;
        _clock.Restart();
        CompositionTarget.Rendering += OnFrame; // subscribed only while moving
    }

    /// <summary>Another tab, or a card, needs a different size. Moves there only if that can be seen.</summary>
    private void OnHeightChanged()
    {
        if (_controller.Expanded && !_suppressed && !ReducedMotion)
        {
            _height.Target = Body.ExpandedHeight;
            _width.Target = Body.ExpandedWidth;
            StartFrames();
        }
        else
        {
            _height.Snap(Body.ExpandedHeight);
            _width.Snap(Body.ExpandedWidth);
        }
        Apply();
        UpdateRegion();
    }

    private void Hold(HoldReason reason)
    {
        _holds.Add(reason);
        _controller.Send(IslandInput.Hold);
    }

    private void Release(HoldReason reason)
    {
        if (!_holds.Remove(reason))
            return;
        _controller.Send(IslandInput.Release);
    }

    private void OnPreviewKey(object sender, KeyRoutedEventArgs e)
    {
        var control = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control);
        if (e.Key != VirtualKey.Tab || !control.HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down))
            return;
        var shift = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift);
        Body.MoveTab(shift.HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down) ? -1 : 1);
        e.Handled = true;
    }

    private void OnFrame(object? sender, object e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double delta = now - _lastFrame;
        _lastFrame = now;
        if (_frames++ > 0)
            _longestGap = Math.Max(_longestGap, delta);

        double step = delta * _settings.AnimationSpeedPercent / 100.0;
        _animator.Advance(step);
        _height.Advance(step);
        _width.Advance(step);
        Apply();

        if (!_animator.IsSettled || !_height.IsSettled || !_width.IsSettled)
            return;

        CompositionTarget.Rendering -= OnFrame;
        _animating = false;
        UpdateRegion();
        _logger.LogInformation("animation to {Target}: {Frames} frames in {Ms:F0} ms, longest gap {Gap:F1} ms",
            _controller.Expanded ? 1 : 0, _frames, now * 1000, _longestGap * 1000);
    }

    private void Apply()
    {
        var shape = IslandLayout.Shape(_settings.Mode, _animator.Progress, _height.Value, _settings.CornerRadius, _width.Value);
        Pill.Width = shape.Width;
        Pill.Height = shape.Height;
        Pill.Margin = new Thickness(0, shape.TopGap, 0, 0);
        Pill.CornerRadius = new CornerRadius(shape.TopRadius, shape.TopRadius, shape.BottomRadius, shape.BottomRadius);
        Pill.BorderThickness = new Thickness(1, shape.TopGap > 0 ? 1 : 0, 1, 1); // a notch has no edge against the screen
        // Solid as soon as it starts to open; fades as the last of it closes; unseen under a file drag.
        Pill.Opacity = _controller.Expanded || ClosedButShown ? 1 : Math.Clamp(_animator.Progress * 4, 0, 1);
        Body.ApplyProgress(_animator.Progress, _animator.ContentOpacity);
    }
}
