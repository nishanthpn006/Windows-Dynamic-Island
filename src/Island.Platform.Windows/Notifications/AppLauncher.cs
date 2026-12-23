using System.ComponentModel;
using System.Diagnostics;
using Island.Platform.Windows.Windowing;
using Microsoft.Extensions.Logging;

namespace Island.Platform.Windows.Notifications;

/// <summary>
/// Starts an app by its application id the way the Start menu does, through the shell's Apps folder.
/// An app that keeps one instance brings its own window forward.
/// </summary>
public static class AppLauncher
{
    public static bool Start(string appId, ILogger logger)
    {
        try
        {
            // The click was ours, so the right to come to the front is ours to pass on.
            Native.AllowSetForegroundWindow(-1);
            Process.Start(new ProcessStartInfo(@"shell:AppsFolder\" + appId) { UseShellExecute = true })?.Dispose();
            return true;
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException or InvalidOperationException)
        {
            logger.LogWarning("A notification's app could not be started: {Error}", e.GetType().Name);
            return false;
        }
    }
}
