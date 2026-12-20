using System.ComponentModel;
using System.Diagnostics;
using Island.Core.Controls;
using Island.Core.Display;
using Island.Core.Settings;
using Island.Platform.Windows.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Island.App.Island;

/// <summary>
/// Volume and brightness are changed here. The buttons below only open parts of Windows, and are
/// labelled so: none of them shows an on or off state.
/// </summary>
public sealed partial class ControlsView : UserControl
{
    private readonly BrightnessService _brightness = new();
    private readonly LatestSender _brightnessSender;
    private AudioService? _audio;
    private Func<DisplayInfo?> _display = () => null;
    private bool _live, _writing;
    private readonly Button _mute;
    private readonly FontIcon _muteIcon = new() { Glyph = "\uE767", FontSize = 15 };
    private readonly TextBlock _muteState = State();
    private readonly Dictionary<string, (Button Tile, TextBlock State)> _tiles = [];
    private IslandSettings _settings = new();

    public ControlsView()
    {
        InitializeComponent();
        _mute = Tile(_muteIcon, "Mute", _muteState);
        _mute.Click += OnMute;
        AutomationProperties.SetAutomationId(_mute, "Mute");
        _brightnessSender = new(SendBrightness);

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
        if (settings.ShowVolume)
            ShortcutPanel.Children.Add(_mute);
        foreach (var shortcut in shortcuts)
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
        }
    }

    private Button ButtonFor(Shortcut shortcut)
    {
        var state = State();
        // Only Wi-Fi and Bluetooth can be read; the rest just open the part of Windows that has the switch.
        state.Text = shortcut.Id is "wifi" or "bluetooth" ? "…" : "Open ↗";
        var button = Tile(new FontIcon { Glyph = shortcut.Glyph, FontSize = 15 }, shortcut.Label, state);
        AutomationProperties.SetName(button, "Open " + shortcut.Label);
        button.Click += (_, _) => Open(shortcut);
        _tiles[shortcut.Id] = (button, state);
        return button;
    }

    private static TextBlock State() => new() { FontSize = 9.5, Opacity = 0.6 };

    private static Button Tile(FontIcon icon, string label, TextBlock state)
    {
        icon.HorizontalAlignment = HorizontalAlignment.Left;
        var content = new StackPanel();
        content.Children.Add(icon);
        content.Children.Add(new TextBlock
        {
            Text = label, FontSize = 10.5, Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis,
        });
        content.Children.Add(state);
        return new Button
        {
            Content = content, Width = 88, Height = 52, Padding = new Thickness(8, 1, 6, 1), MinWidth = 0,
            HorizontalContentAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(12),
            Background = (Brush)Application.Current.Resources["IslandTileBrush"], BorderThickness = new Thickness(0),
        };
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
            tile.Tile.Background = (Brush)Application.Current.Resources[on == true ? "IslandOnBrush" : "IslandTileBrush"];
            AutomationProperties.SetHelpText(tile.Tile, on is null ? "" : tile.State.Text);
        }
    }

    private void Open(Shortcut shortcut)
    {
        try
        {
            Process.Start(new ProcessStartInfo(shortcut.Target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            Say($"Windows could not open {shortcut.Label}.");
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
        _muteIcon.Glyph = muted ? "\uE74F" : "\uE767";
        _muteState.Text = state is null ? "No device" : muted ? "Muted" : "Sound on";
        _mute.Background = (Brush)Application.Current.Resources[muted ? "IslandOnBrush" : "IslandTileBrush"];
        AutomationProperties.SetName(_mute, state is null ? "No output device" : muted ? "Unmute" : "Mute");
    }

    private void OnMute(object sender, RoutedEventArgs e) => _audio?.SetMuted(!(_audio.Current?.Muted ?? false));

    private void OnVolumeChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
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
        Say(percent is null ? "Brightness cannot be changed from here on this display." : null);
    }

    private async void OnBrightnessChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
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
