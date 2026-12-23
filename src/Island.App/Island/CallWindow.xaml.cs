using Island.Core.Calls;
using Island.Core.Display;
using Island.Core.Settings;
using Island.Platform.Windows.Calls;
using Island.Platform.Windows.Controls;
using Island.Platform.Windows.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Island.App.Island;

/// <summary>
/// The pill for the call in progress, at the top centre. It can mute the PC's microphone, unmuting what it
/// muted when the call ends, and end a call whose app's call window it can see.
/// </summary>
public sealed partial class CallWindow : Window
{
    private const double Width = 406, Height = 76, Margin = 8;

    private readonly IslandWindowInterop _window;
    private readonly AudioService _microphone = new(microphone: true);
    private readonly Func<DisplayInfo?> _display;
    private readonly Func<double> _clearance; // how far down the island leaves room, in DIPs
    private IslandSettings _settings = new();
    private ActiveCall? _call;
    private bool _suppressed, _mutedHere;

    public CallWindow(Func<DisplayInfo?> display, Func<double> clearance)
    {
        (_display, _clearance) = (display, clearance);
        InitializeComponent();
        Title = "Island call";
        _window = new IslandWindowInterop(this);
        _window.DisplayChanged += Place;
        _microphone.Changed += ShowMicrophone;
        Closed += (_, _) =>
        {
            End();
            _microphone.Dispose();
        };
    }

    /// <summary>A button of the app's call window was to be pressed; says how it went.</summary>
    public event Action<string>? EndTried;

    public bool Showing => _call is not null && !_suppressed;

    /// <summary>How far down something under the pill has to start, in DIPs.</summary>
    public double Bottom => Math.Max(Margin, _clearance()) + Height;

    public void Apply(IslandSettings settings)
    {
        _settings = settings;
        var surface = IslandThemes.Apply(settings.Theme);
        surface.Opacity = settings.OpacityPercent / 100.0;
        Pill.Background = surface;
        Describe();
    }

    public void Show(ActiveCall call)
    {
        _call = call;
        _microphone.SetLive(true);
        ShowMicrophone();
        EndCall.Visibility = call.CanEnd ? Visibility.Visible : Visibility.Collapsed;
        Accept.Visibility = call.Ringing ? Visibility.Visible : Visibility.Collapsed;
        string end = call.Ringing ? "Decline call" : "End call";
        AutomationProperties.SetName(EndCall, end);
        ToolTipService.SetToolTip(EndCall, end);
        Describe();
        Place();
        if (!_suppressed)
            _window.Show();
    }

    public void Tick(DateTimeOffset now)
    {
        if (_call is { } call)
            Time.Text = call.Ringing ? "Incoming" : CallTracker.Duration(now - call.Started);
    }

    public void End()
    {
        if (_call is null)
            return;
        if (_mutedHere)
            _microphone.SetMuted(false);
        (_call, _mutedHere) = (null, false);
        _microphone.SetLive(false);
        _window.Hide();
    }

    public void Suppress(bool suppressed)
    {
        _suppressed = suppressed;
        if (suppressed)
            _window.Hide();
        else if (_call is not null)
        {
            Place();
            _window.Show();
        }
    }

    public void KeepOnTop()
    {
        if (Showing)
            _window.Raise();
    }

    public void Place()
    {
        if (_call is null || _display() is not { } display)
            return;
        var target = NotificationPlacement.TopCentre(display, Width, Height, Math.Max(Margin, _clearance()));
        _window.SetBounds(target);
        // Crossing to a monitor with another scale makes Windows resize the window; put it back.
        if (_window.Bounds != target)
            _window.SetBounds(target);
    }

    private void Describe()
    {
        if (_call is not { } call)
            return;
        // With previews off, names stay off the screen here as they do on a notification.
        string? caller = _settings.NotificationPreviews ? call.Caller : null;
        Who.Text = caller ?? call.App + " call";
        Source.Text = caller is null ? "Call on PC" : call.App + " · Call on PC";
        Initials.Text = caller is null ? "" : CallTracker.Initials(caller);
        NoName.Visibility = Initials.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowMicrophone()
    {
        var state = _microphone.Current;
        bool muted = state?.Muted == true;
        Mic.Visibility = state is null || _call?.Ringing == true ? Visibility.Collapsed : Visibility.Visible;
        MicIcon.Glyph = muted ? "\uEC54" : "\uE720";
        Mic.Background = (Brush)Application.Current.Resources[muted ? "IslandBarBrush" : "IslandChipIconBrush"];
        Mic.Foreground = (Brush)Application.Current.Resources[muted ? "IslandInkBrush" : "IslandBarBrush"];
        string action = muted ? "Unmute this PC's microphone" : "Mute this PC's microphone";
        AutomationProperties.SetName(Mic, action);
        ToolTipService.SetToolTip(Mic, action);
    }

    // The pill stays until the call window has really closed.
    private void OnEndCall(object sender, RoutedEventArgs e) => Press(accept: false);

    private void OnAccept(object sender, RoutedEventArgs e) => Press(accept: true);

    private async void Press(bool accept)
    {
        if (_call?.App is { } app)
            EndTried?.Invoke(await Task.Run(() => CallScreens.Press(app, accept)));
    }

    private void OnMic(object sender, RoutedEventArgs e)
    {
        if (_microphone.Current is not { } state)
            return;
        _mutedHere = !state.Muted;
        _microphone.SetMuted(!state.Muted);
    }
}
