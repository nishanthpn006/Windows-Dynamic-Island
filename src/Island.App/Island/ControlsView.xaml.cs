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

namespace Island.App.Island;

/// <summary>
/// Volume and brightness are changed here. The cards beside them open parts of Windows; only Wi-Fi,
/// Bluetooth, mute, battery and the power mode show a state, because only those can be read.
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
        if (_live)
            ReadRadios();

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
            ReadBrightness();
            ReadRadios();
            ReadBattery();
            MarkMode(PowerModeReader.Read());
        }
    }

    private Button ButtonFor(Shortcut shortcut)
    {
        var state = State();
        // Only Wi-Fi and Bluetooth can be read; the rest just open the part of Windows that has the switch.
        state.Text = shortcut.Id is "wifi" or "bluetooth" ? "…" : "Open ↗";
        var button = Tile(shortcut.Glyph, shortcut.Label, state);
        AutomationProperties.SetName(button, "Open " + shortcut.Label);
        button.Click += (_, _) => Open(shortcut.Target, shortcut.Label);
        _tiles[shortcut.Id] = (button, state);
        return button;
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
        string[] labels = ["Battery saver", "Balanced", "Performance"];
        for (int i = 0; i < labels.Length; i++)
        {
            var mode = new Button
            {
                Content = labels[i], FontSize = 12, Padding = new Thickness(0), MinWidth = 0, MinHeight = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(0),
            };
            // A highlight only: choosing the mode happens in Windows Settings.
            ToolTipService.SetToolTip(mode, "Change the power mode in Windows Settings");
            mode.Click += (_, _) => Open("ms-settings:powersleep", "power settings");
            Grid.SetColumn(mode, i);
            PowerRow.Children.Add(_modes[i] = mode);
        }
        MarkMode(null);
    }

    private void MarkMode(PowerMode? current)
    {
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
            AutomationProperties.SetName(_modes[i], $"Power mode {_modes[i].Content}{(on ? ", current" : "")}. Opens Windows Settings");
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
        _batteryState.Text = battery.Charging ? "Charging" : battery.OnExternalPower ? "Plugged in" : "On battery";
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

    private async void ReadRadios()
    {
        var (wifi, bluetooth) = await RadioStates.ReadAsync();
        if (!_live)
            return;
        Mark("wifi", wifi);
        Mark("bluetooth", bluetooth);

        void Mark(string id, bool? on)
        {
            if (!_tiles.TryGetValue(id, out var tile))
                return;
            tile.State.Text = on is null ? "Open ↗" : on.Value ? "On" : "Off";
            Light(tile.Tile, on == true);
            AutomationProperties.SetHelpText(tile.Tile, on is null ? "" : tile.State.Text);
        }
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
        Say(percent is null ? "Brightness cannot be changed from here on this display." : null);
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
