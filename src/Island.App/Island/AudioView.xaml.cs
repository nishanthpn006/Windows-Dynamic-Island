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

/// <summary>The output and microphone in use, and muting them. Choosing another device is left to Windows.</summary>
public sealed partial class AudioView : UserControl
{
    private AudioService? _output, _microphone;
    private bool _writing;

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
        Level.IsEnabled = Speaker.IsEnabled = state is not null;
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
        MicState.Text = state is null ? "No microphone" : muted ? "Muted" : "Mic on";
        MicHint.Text = state is null ? "" : muted ? "Click to unmute" : "Click to mute";
        MicIcon.Glyph = muted ? "\uEC54" : "\uE720";
        MicIcon.Foreground = new SolidColorBrush(muted ? ColorHelper.FromArgb(255, 255, 105, 97) : Colors.White);
        Mic.Background = new SolidColorBrush(muted ? ColorHelper.FromArgb(255, 90, 30, 34) : ColorHelper.FromArgb(255, 24, 72, 42));
        AutomationProperties.SetName(Mic, muted ? "Unmute microphone" : "Mute microphone");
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
