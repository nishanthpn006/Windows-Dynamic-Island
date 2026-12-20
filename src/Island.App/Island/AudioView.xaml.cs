using System.ComponentModel;
using System.Diagnostics;
using Island.Platform.Windows.Controls;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Island.App.Island;

/// <summary>The output and microphone in use: choosing them, and muting them.</summary>
public sealed partial class AudioView : UserControl
{
    private AudioService? _output, _microphone;
    private bool _writing;
    private AudioService? _choosing; // the list is showing this one's devices

    public AudioView() => InitializeComponent();

    public Control DefaultFocus => SoundSettings;

    internal void Attach(AudioService output, AudioService microphone)
    {
        (_output, _microphone) = (output, microphone);
        output.Changed += ShowOutput;
        microphone.Changed += ShowMicrophone;
        ShowOutput();
        ShowMicrophone();
    }

    private void ShowOutput()
    {
        var state = _output?.Current;
        OutputName.Text = state is null ? "No output device" : _output!.DeviceName ?? "Default device";
        ShowDevices();
        Level.IsEnabled = Speaker.IsEnabled = state is not null;
        AutomationProperties.SetName(OutputDevice, "Output device: " + OutputName.Text);
        _writing = true;
        Level.Value = state?.Volume ?? 0;
        _writing = false;
        bool muted = state?.Muted == true;
        SpeakerIcon.Glyph = muted ? "\uE74F" : "\uE767";
        AutomationProperties.SetName(Speaker, muted ? "Unmute output" : "Mute output");
    }

    private void ShowMicrophone()
    {
        var state = _microphone?.Current;
        bool muted = state?.Muted == true;
        InputName.Text = state is null ? "No microphone" : _microphone!.DeviceName ?? "Default device";
        Mic.IsEnabled = state is not null;
        AutomationProperties.SetName(InputDevice, "Microphone: " + InputName.Text);
        MicState.Text = state is null ? "No microphone" : muted ? "Muted" : "Mic on";
        MicHint.Text = state is null ? "" : muted ? "Click to unmute" : "Click to mute";
        MicIcon.Glyph = muted ? "\uEC54" : "\uE720";
        MicIcon.Foreground = new SolidColorBrush(muted ? ColorHelper.FromArgb(255, 255, 105, 97) : Colors.White);
        Mic.Background = new SolidColorBrush(muted ? ColorHelper.FromArgb(255, 90, 30, 34) : ColorHelper.FromArgb(255, 24, 72, 42));
        AutomationProperties.SetName(Mic, muted ? "Unmute microphone" : "Mute microphone");
        ShowDevices();
    }

    private void OnChooseOutput(object sender, RoutedEventArgs e) => Choose(_output, "Play sound through");

    private void OnChooseInput(object sender, RoutedEventArgs e) => Choose(_microphone, "Use this microphone");

    private void OnBack(object sender, RoutedEventArgs e) => Choose(null, "");

    // A list inside the island: a drop-down of its own would be cut off at the island's edge.
    private void Choose(AudioService? service, string title)
    {
        _choosing = service;
        ChooserTitle.Text = title;
        Chooser.Visibility = service is null ? Visibility.Collapsed : Visibility.Visible;
        Cards.Visibility = service is null ? Visibility.Visible : Visibility.Collapsed;
        ShowDevices();
    }

    private void ShowDevices()
    {
        Choices.Children.Clear();
        if (_choosing is not { } service)
            return;
        foreach (var device in service.Devices())
        {
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(new FontIcon { Glyph = "\uE73E", FontSize = 11, Opacity = device.InUse ? 1 : 0 });
            var name = new TextBlock { Text = device.Name, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(name, 1);
            row.Children.Add(name);
            var choice = new Button
            {
                Style = (Style)Application.Current.Resources["ChipButton"],
                Content = row,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            AutomationProperties.SetName(choice, device.InUse ? device.Name + ", in use" : "Use " + device.Name);
            choice.Click += (_, _) =>
            {
                bool done = service.Use(device.Id); // also for the one in use: calls may be on another
                Choose(null, "");
                if (!done)
                    OutputName.Text = "Windows did not switch the device.";
            };
            Choices.Children.Add(choice);
        }
        if (Choices.Children.Count == 0)
            Choices.Children.Add(new TextBlock { Text = "No devices found.", FontSize = 12, Opacity = 0.6 });
    }

    private void OnMic(object sender, RoutedEventArgs e)
    {
        if (_microphone?.Current is { } state)
            _microphone.SetMuted(!state.Muted);
    }

    private void OnSpeaker(object sender, RoutedEventArgs e)
    {
        if (_output?.Current is { } state)
            _output.SetMuted(!state.Muted);
    }

    private void OnLevel(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_writing)
            _output?.SetVolume((int)e.NewValue);
    }

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true })?.Dispose();
        }
        catch (Exception x) when (x is Win32Exception or FileNotFoundException)
        {
            OutputName.Text = "Windows could not open Sound settings.";
        }
    }
}
