using System.ComponentModel;
using System.Diagnostics;
using Island.Core.Controls;
using Island.Core.Display;
using Island.Core.Settings;
using Island.Platform.Windows.Controls;
using Island.Platform.Windows.Widgets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using RadioKind = global::Windows.Devices.Radios.RadioKind;

namespace Island.App.Island;

/// <summary>
/// Volume, brightness, mute, Wi-Fi, Bluetooth and the power mode are changed here. Windows offers apps no
/// way to switch Night light, Airplane mode, Do not disturb or energy saver, so those open Settings; a
/// state is shown only where Windows reports one.
/// </summary>
public sealed partial class ControlsView : UserControl
{
    private readonly BrightnessService _brightness = new();
    private readonly LatestSender _brightnessSender;
    private AudioService? _audio;
    private Func<DisplayInfo?> _display = () => null;
    private bool _live, _writing;
    private readonly Button _mute;
    private readonly FontIcon _muteIcon = new() { Glyph = "\uE767", FontSize = 13 };
    private readonly TextBlock _muteState = State();
    private readonly Dictionary<string, (Button Tile, TextBlock State)> _tiles = [];
    private IslandSettings _settings = new();
    private readonly Button[] _modes = new Button[3];
    private readonly Button _batteryTile;
    private readonly TextBlock _batteryTitle = new(), _batteryState = State();
    private readonly RadioControl _radios = new();
    private readonly DoNotDisturbReader _quiet = new();
    private readonly PowerWatch _power = new();
    private readonly Dictionary<RadioKind, bool> _turning = [];
    private bool _radiosRead;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _modeCheck;
    private const string NoBrightness = "Brightness cannot be changed from here on this display.";

    public ControlsView()
    {
        InitializeComponent();
        _mute = Tile(_muteIcon, "Mute", _muteState);
        _mute.Click += OnMute;
        AutomationProperties.SetAutomationId(_mute, "Mute");
        _brightnessSender = new(SendBrightness);
        _batteryTile = Tile(new FontIcon { Glyph = "\uE83F", FontSize = 13 }, "Battery", _batteryState, _batteryTitle);
        _batteryTile.Click += (_, _) => Open("ms-settings:powersleep", "power settings");
        AutomationProperties.SetName(_batteryTile, "Open battery settings");
        AutomationProperties.SetAutomationId(_batteryTile, "BatteryTile");
        ToolTipService.SetToolTip(_batteryTile, "Windows has no way for apps to switch energy saver. Opens Settings");
        // Windows tells no one when the power mode changes, so look while the row can be seen.
        _modeCheck = DispatcherQueue.CreateTimer();
        _modeCheck.Interval = TimeSpan.FromSeconds(2);
        _modeCheck.Tick += (_, _) =>
        {
            var mode = PowerModeReader.Read();
            if (mode != _markedMode)
                MarkMode(mode);
        };
        _radios.Changed += () => OnScreen(() => { _radiosRead = true; MarkRadios(); });
        _quiet.Changed += () => OnScreen(MarkQuiet);
        _power.PowerChanged += () => OnScreen(ReadPower);
        _power.BrightnessChanged += () => OnScreen(() =>
        {
            if (!IsDragging)
                ReadBrightness();
        });
        AddModes();
        PaintLevels();

        // Sliders handle these themselves, so ask to hear them anyway.
        foreach (var slider in new[] { Volume, Brightness })
        {
            slider.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => IsDragging = true), true);
            var release = new PointerEventHandler((_, _) => IsDragging = false);
            slider.AddHandler(PointerReleasedEvent, release, true);
            slider.AddHandler(PointerCaptureLostEvent, release, true);
        }
        Show(_settings);
    }

    /// <summary>True while a slider thumb is held, when the pointer may stray outside the island.</summary>
    public bool IsDragging { get; private set; }

    public Control DefaultFocus => _mute;

    internal void Attach(AudioService audio, Func<DisplayInfo?> display)
    {
        (_audio, _display) = (audio, display);
        audio.Changed += ShowVolume;
        ShowVolume();
    }

    public void Show(IslandSettings settings)
    {
        _settings = settings;
        VolumeRow.Visibility = Visible(settings.ShowVolume);
        BrightnessRow.Visibility = Visible(settings.ShowBrightness);
        if (!settings.ShowBrightness)
            Note.Visibility = Visibility.Collapsed;

        var shortcuts = Shortcuts.Visible(settings.HiddenShortcuts);
        _tiles.Clear();
        ShortcutPanel.Children.Clear();
        // Wi-Fi to Do not disturb, then mute and battery, then the rest.
        string[] first = ["wifi", "bluetooth", "nightlight", "dnd"];
        foreach (var shortcut in shortcuts.Where(x => first.Contains(x.Id)))
            ShortcutPanel.Children.Add(ButtonFor(shortcut));
        if (settings.ShowVolume)
            ShortcutPanel.Children.Add(_mute);
        ShortcutPanel.Children.Add(_batteryTile);
        foreach (var shortcut in shortcuts.Where(x => !first.Contains(x.Id)))
            ShortcutPanel.Children.Add(ButtonFor(shortcut));
        MarkRadios();
        MarkQuiet();

        static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Volume is followed, and brightness read, only while this can be seen.</summary>
    public void SetLive(bool live)
    {
        if (live == _live)
            return;
        _live = live;
        IsDragging = false;
        if (live)
        {
            _power.Start();
            _modeCheck.Start();
            _quiet.Start();
            _ = _radios.StartAsync();
            Say(null);
            ReadBrightness();
            ReadPower();
            MarkQuiet();
        }
        else
        {
            _power.Stop();
            _modeCheck.Stop();
            _quiet.Stop();
            _radios.Stop();
        }
    }

    /// <summary>Windows reports changes from its own threads, and may do so after the panel is gone.</summary>
    private void OnScreen(Action update) => DispatcherQueue.TryEnqueue(() =>
    {
        if (_live)
            update();
    });

    private void ReadPower()
    {
        ReadBattery();
        MarkMode(PowerModeReader.Read());
    }

    private static RadioKind? RadioFor(string id) => id switch
    {
        "wifi" => RadioKind.WiFi,
        "bluetooth" => RadioKind.Bluetooth,
        _ => null,
    };

    private Button ButtonFor(Shortcut shortcut)
    {
        var state = State();
        var button = Tile(shortcut.Glyph, shortcut.Label, state);
        AutomationProperties.SetAutomationId(button, "Tile_" + shortcut.Id);
        if (RadioFor(shortcut.Id) is { } kind)
        {
            button.Click += (_, _) => ToggleRadio(kind, shortcut);
        }
        else
        {
            // Settings and Task Manager are places to go, not switches.
            state.Text = shortcut.Id is "settings" or "taskmanager" ? "Open ↗" : "Settings ↗";
            AutomationProperties.SetName(button, "Open " + shortcut.Label);
            if (shortcut.Id is "nightlight" or "airplane" or "dnd")
                ToolTipService.SetToolTip(button, "Windows has no way for apps to switch this. Opens Settings");
            button.Click += (_, _) => Open(shortcut.Target, shortcut.Label);
        }
        _tiles[shortcut.Id] = (button, state);
        return button;
    }

    private void MarkRadios()
    {
        foreach (var (id, tile) in _tiles)
        {
            if (RadioFor(id) is not { } kind)
                continue;
            bool? on = _radios.IsOn(kind);
            bool? turning = _turning.TryGetValue(kind, out bool wanted) ? wanted : null;
            string label = Shortcuts.All.First(x => x.Id == id).Label;
            tile.State.Text = _radiosRead ? SwitchText.For(on, turning) : "…";
            tile.Tile.IsEnabled = on is not null && turning is null;
            Light(tile.Tile, on == true);
            AutomationProperties.SetName(tile.Tile, $"{label}, {tile.State.Text}");
        }
    }

    private void MarkQuiet()
    {
        if (!_tiles.TryGetValue("dnd", out var tile))
            return;
        bool? on = _quiet.IsOn;
        tile.State.Text = on is null ? "Settings ↗" : on.Value ? "On ↗" : "Off ↗";
        Light(tile.Tile, on == true);
        AutomationProperties.SetHelpText(tile.Tile, on is null ? "" : on.Value ? "On" : "Off");
    }

    private async void ToggleRadio(RadioKind kind, Shortcut shortcut)
    {
        // One change at a time: the button is also disabled until Windows has answered.
        if (_turning.ContainsKey(kind) || _radios.IsOn(kind) is not { } on)
            return;
        _turning[kind] = !on;
        Say(null);
        MarkRadios();
        var result = await _radios.SetAsync(kind, !on);
        _turning.Remove(kind);
        MarkRadios(); // shows what the radio now reports, not what was asked for
        if (result == RadioResult.Failed)
        {
            Say($"{shortcut.Label} could not be switched.");
        }
        else if (result == RadioResult.Denied)
        {
            Say($"Windows did not allow {shortcut.Label} to be switched here.");
            Open(shortcut.Target, shortcut.Label);
        }
    }

    private static TextBlock State() => new() { FontSize = 11, Opacity = 0.75 };

    private static Button Tile(string glyph, string label, TextBlock state) =>
        Tile(new FontIcon { Glyph = glyph, FontSize = 13 }, label, state);

    private static Button Tile(FontIcon icon, string label, TextBlock state, TextBlock? title = null)
    {
        title ??= new TextBlock();
        title.Text = label;
        title.FontSize = 12;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        var content = new StackPanel();
        content.Children.Add(new Border
        {
            Child = icon, Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 0, 3),
            HorizontalAlignment = HorizontalAlignment.Left, Background = Token("IslandChipIconBrush"),
        });
        content.Children.Add(title);
        content.Children.Add(state);
        return new Button
        {
            Content = content, Width = 92, Height = 75, Padding = new Thickness(9, 3, 6, 3), MinWidth = 0,
            HorizontalContentAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(14),
            Background = Token("IslandTileBrush"), BorderThickness = new Thickness(0),
        };
    }

    private static Brush Token(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>A card that is on is tinted, and so is the circle behind its icon.</summary>
    private static void Light(Button tile, bool on)
    {
        tile.Background = Token(on ? "IslandOnBrush" : "IslandTileBrush");
        if (tile.Content is StackPanel { Children: [Border circle, ..] })
            circle.Background = Token(on ? "IslandAccentBrush" : "IslandChipIconBrush");
    }

    private void AddModes()
    {
        string[] labels = ["Efficiency", "Balanced", "Performance"];
        for (int i = 0; i < labels.Length; i++)
        {
            var mode = new Button
            {
                Content = labels[i], FontSize = 12, Padding = new Thickness(0), MinWidth = 0, MinHeight = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(0),
            };
            var wanted = (PowerMode)i;
            ToolTipService.SetToolTip(mode, "Set the Windows power mode");
            AutomationProperties.SetAutomationId(mode, "Mode_" + wanted);
            mode.Click += (_, _) => SetMode(wanted);
            Grid.SetColumn(mode, i);
            PowerRow.Children.Add(_modes[i] = mode);
        }
        MarkMode(null);
    }

    private void SetMode(PowerMode wanted)
    {
        bool accepted = PowerModeReader.Set(wanted);
        MarkMode(PowerModeReader.Read());
        Say(!accepted ? "Windows did not change the power mode."
            : PowerWatch.EnergySaverOn && wanted != PowerMode.Saver
                ? "Energy saver keeps Windows efficient until it is off."
                : null);
    }

    private PowerMode? _markedMode;

    private void MarkMode(PowerMode? current)
    {
        _markedMode = current;
        for (int i = 0; i < _modes.Length; i++)
        {
            bool on = current == (PowerMode)i;
            var (back, ink) = on ? (Token("IslandBarBrush"), Token("IslandInkBrush"))
                : (new SolidColorBrush(Microsoft.UI.Colors.Transparent), Token("IslandMutedTextBrush"));
            _modes[i].Background = back;
            _modes[i].Foreground = ink;
            // The button's own hover and press colors would hide the highlight.
            _modes[i].Resources["ButtonBackgroundPointerOver"] = on ? back : Token("IslandTileHoverBrush");
            _modes[i].Resources["ButtonForegroundPointerOver"] = on ? ink : new SolidColorBrush(Microsoft.UI.Colors.White);
            AutomationProperties.SetName(_modes[i], $"Power mode {_modes[i].Content}{(on ? ", current" : "")}");
        }
    }

    private void ReadBattery()
    {
        var battery = BatteryReader.Read();
        bool present = battery is { Present: true };
        _batteryTile.Visibility = present ? Visibility.Visible : Visibility.Collapsed;
        if (!present)
            return;
        _batteryTitle.Text = battery!.Percent is { } percent ? $"{percent}%" : "Battery";
        bool saver = PowerWatch.EnergySaverOn;
        _batteryState.Text = (saver ? "Saver on" : battery.Charging ? "Charging"
            : battery.OnExternalPower ? "Plugged in" : "On battery") + " ↗";
        Light(_batteryTile, saver);
        if (_batteryTile.Content is StackPanel { Children: [Border { Child: FontIcon icon }, ..] })
            icon.Foreground = Token(global::Island.Core.Widgets.Battery.IsLow(battery) ? "IslandBarBrush" : "IslandGoodBrush");
    }

    /// <summary>Text and icons turn to ink once the light bar is under them.</summary>
    private void PaintLevels()
    {
        Paint(BrightnessText, Brightness.Value >= 87);
        Paint(VolumeText, Volume.Value >= 87);
        BrightnessIcon.Foreground = Token(Brightness.Value >= 18 ? "IslandInkBrush" : "IslandBarBrush");
        VolumeIcon.Foreground = Token(Volume.Value >= 18 ? "IslandInkBrush" : "IslandBarBrush");

        static void Paint(TextBlock text, bool covered) => text.Foreground = Token(covered ? "IslandInkBrush" : "IslandBarBrush");
    }

    private void Open(string target, string label)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            Say($"Windows could not open {label}.");
        }
    }

    private void ShowVolume()
    {
        var state = _audio?.Current;
        Volume.IsEnabled = _mute.IsEnabled = state is not null;
        _writing = true;
        if (!IsDragging)
            Volume.Value = state?.Volume ?? 0;
        _writing = false;
        VolumeText.Text = state is null ? "" : $"{state.Volume}%";
        bool muted = state?.Muted ?? false;
        _muteIcon.Glyph = VolumeIcon.Glyph = muted ? "\uE74F" : "\uE767";
        PaintLevels();
        _muteState.Text = state is null ? "No device" : muted ? "Muted" : "Sound on";
        Light(_mute, muted);
        AutomationProperties.SetName(_mute, state is null ? "No output device" : muted ? "Unmute" : "Mute");
    }

    private void OnMute(object sender, RoutedEventArgs e) => _audio?.SetMuted(!(_audio.Current?.Muted ?? false));

    private void OnVolumeChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        PaintLevels();
        if (!_writing)
            _audio?.SetVolume(Percent.From(e.NewValue));
    }

    private async void ReadBrightness()
    {
        if (_display() is not { } display || !_settings.ShowBrightness)
            return;
        int? percent = await _brightness.GetAsync(display.Bounds, display.IsPrimary);
        if (!_live)
            return;
        Brightness.IsEnabled = percent is not null;
        _writing = true;
        Brightness.Value = percent ?? 0;
        _writing = false;
        BrightnessText.Text = percent is null ? "" : $"{percent}%";
        PaintLevels();
        if (percent is null)
            Say(NoBrightness);
        else if (Note.Text == NoBrightness)
            Say(null);
    }

    private async void OnBrightnessChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        PaintLevels();
        if (_writing)
            return;
        int percent = Percent.From(e.NewValue);
        BrightnessText.Text = $"{percent}%";
        await _brightnessSender.Send(percent);
    }

    private async Task SendBrightness(int percent)
    {
        if (_display() is { } display && !await _brightness.SetAsync(display.Bounds, display.IsPrimary, percent))
            Say("Windows did not accept that brightness.");
    }

    private void Say(string? message)
    {
        Note.Text = message ?? "";
        Note.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }
}
