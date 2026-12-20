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
    private IslandSettings _settings = new();

    public ControlsView()
    {
        InitializeComponent();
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

    public Control DefaultFocus => Mute;

    internal void Attach(AudioService audio, Func<DisplayInfo?> display)
    {
        (_audio, _display) = (audio, display);
        audio.Changed += ShowVolume;
    }

    public void Show(IslandSettings settings)
    {
        _settings = settings;
        VolumeRow.Visibility = Visible(settings.ShowVolume);
        BrightnessRow.Visibility = Visible(settings.ShowBrightness);
        if (!settings.ShowBrightness)
            Note.Visibility = Visibility.Collapsed;

        var shortcuts = Shortcuts.Visible(settings.HiddenShortcuts);
        ShortcutsTitle.Visibility = Visible(shortcuts.Count > 0);
        ShortcutPanel.Children.Clear();
        foreach (var shortcut in shortcuts)
            ShortcutPanel.Children.Add(ButtonFor(shortcut));

        static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Volume is followed, and brightness read, only while this can be seen.</summary>
    public void SetLive(bool live)
    {
        if (live == _live)
            return;
        _live = live;
        IsDragging = false;
        _audio?.SetLive(live);
        if (live)
            ReadBrightness();
    }

    private Button ButtonFor(Shortcut shortcut)
    {
        var content = new StackPanel { Spacing = 4 };
        content.Children.Add(new FontIcon { Glyph = shortcut.Glyph, FontSize = 16 });
        content.Children.Add(new TextBlock
        {
            Text = shortcut.Label, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center,
        });
        var button = new Button
        {
            Content = content, Width = 90, Height = 54, Padding = new Thickness(0), BorderThickness = new Thickness(0),
        };
        AutomationProperties.SetName(button, "Open " + shortcut.Label);
        button.Click += (_, _) => Open(shortcut);
        return button;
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
        Volume.IsEnabled = Mute.IsEnabled = state is not null;
        _writing = true;
        if (!IsDragging)
            Volume.Value = state?.Volume ?? 0;
        _writing = false;
        VolumeText.Text = state is null ? "" : $"{state.Volume}%";
        bool muted = state?.Muted ?? false;
        MuteIcon.Glyph = muted ? "\uE74F" : "\uE767";
        AutomationProperties.SetName(Mute, state is null ? "No output device" : muted ? "Unmute" : "Mute");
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
