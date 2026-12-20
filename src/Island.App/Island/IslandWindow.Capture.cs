using System.Runtime.InteropServices;
using Island.Core.Display;
using Island.Platform.Windows.Capture;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;

namespace Island.App.Island;

/// <summary>Screenshots and screen recording, of the monitor the island is on.</summary>
public sealed partial class IslandWindow
{
    private ScreenRecorder? _recorder;
    private DispatcherQueueTimer? _recordingClock;
    private bool _recordingBusy; // starting or stopping

    public bool IsRecording => _recorder is not null;

    private void AttachCapture()
    {
        Body.Launcher.ScreenshotRequested += TakeScreenshot;
        Body.Launcher.RecordRequested += ToggleRecording;
        if (!ScreenRecorder.IsSupported)
            Body.Launcher.DisableRecording("This version of Windows cannot record the screen.");
    }

    private DisplayInfo? Screen => DisplayPlacement.Choose(_displays.Displays, _settings);

    /// <summary>The usual Windows folder, then one in the user's profile that Windows does not protect.</summary>
    private static string[] Folders(Environment.SpecialFolder root, string name) =>
    [
        Path.Combine(Environment.GetFolderPath(root), name),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Island Captures"),
    ];

    private static string Saved(string file)
    {
        var folder = Path.GetDirectoryName(file)!;
        return Path.GetFileName(folder) == "Island Captures"
            ? "Windows protects that folder. Saved to your profile's Island Captures."
            : $"Saved to {Path.GetFileName(Path.GetDirectoryName(folder))}\\{Path.GetFileName(folder)}.";
    }

    private async void TakeScreenshot()
    {
        if (Screen is not { } screen)
            return;
        try
        {
            Screenshot.Exclude(_window.Handle, true); // the picture is of what is under the island
            await Task.Delay(80);
            Body.Launcher.Say(Saved(await Screenshot.SaveAsync(
                screen.Bounds, Folders(Environment.SpecialFolder.MyPictures, "Screenshots"))));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or COMException)
        {
            Fail("The screenshot could not be taken.", e);
        }
        finally
        {
            Screenshot.Exclude(_window.Handle, false);
        }
    }

    private async void ToggleRecording()
    {
        if (_recorder is not null)
        {
            StopRecording();
            return;
        }
        if (_recordingBusy || Screen is not { } screen)
            return;
        _recordingBusy = true;
        var recorder = new ScreenRecorder();
        try
        {
            await recorder.StartAsync(screen.Bounds, Folders(Environment.SpecialFolder.MyVideos, "Recordings"));
            _recorder = recorder;
            recorder.Ended += () => DispatcherQueue.TryEnqueue(() =>
            {
                if (_recorder == recorder)
                    StopRecording();
            });
            _recordingClock ??= CreateRecordingClock();
            _recordingClock.Start();
            ShowRecordingTime();
            ShowClosed();
            Body.Launcher.Say("Recording this screen, without sound.");
            _logger.LogInformation("recording started");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or COMException)
        {
            recorder.Dispose();
            Fail("Recording could not start.", e);
        }
        finally
        {
            _recordingBusy = false;
        }
    }

    public async void StopRecording() => await StopRecordingAsync();

    private async Task StopRecordingAsync()
    {
        if (_recorder is not { } recorder || _recordingBusy)
            return;
        _recordingBusy = true;
        _recordingClock?.Stop();
        try
        {
            await recorder.StopAsync();
            Body.Launcher.Say(Saved(recorder.Path!));
            _logger.LogInformation("recording saved after {Seconds:F0} s", recorder.Elapsed.TotalSeconds);
        }
        catch (Exception e) // whatever the encoder reports, the app carries on
        {
            Fail("The recording could not be finished.", e);
        }
        finally
        {
            _recorder = null;
            _recordingBusy = false;
            Body.ShowRecording(null);
            ShowClosed();
        }
    }

    /// <summary>Quitting waits for a recording to be written out, or the file would not play.</summary>
    public async void Quit()
    {
        while (_recordingBusy)
            await Task.Delay(50);
        await StopRecordingAsync();
        Close();
    }

    private DispatcherQueueTimer CreateRecordingClock()
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(500);
        timer.Tick += (_, _) => ShowRecordingTime();
        return timer;
    }

    private void ShowRecordingTime()
    {
        if (_recorder is { } recorder)
            Body.ShowRecording(recorder.Elapsed.ToString(recorder.Elapsed.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss"));
    }

    private void Fail(string message, Exception e)
    {
        _logger.LogWarning("{Message} {Error}", message, e.GetType().Name);
        Body.Launcher.Say(message);
    }
}
