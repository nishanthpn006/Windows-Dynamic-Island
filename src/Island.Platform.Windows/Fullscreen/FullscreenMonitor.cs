using Island.Core.Display;
using Island.Core.Layout;
using Island.Platform.Windows.Windowing;

namespace Island.Platform.Windows.Fullscreen;

/// <summary>
/// Watches the foreground window through window events, with no timer. Create and use on a UI thread,
/// which is where Windows delivers the events.
/// </summary>
public sealed class FullscreenMonitor : IDisposable
{
    private readonly Func<DisplayInfo?> _islandDisplay;
    private readonly Native.WinEventProc _proc; // held so the GC keeps the callback alive
    private readonly nint _foregroundHook;
    private nint _moveHook;
    private uint _movingProcess;

    public bool IsFullscreen { get; private set; }
    public event Action<bool>? FullscreenChanged;
    /// <summary>Another window came to the front.</summary>
    public event Action? ForegroundChanged;

    public FullscreenMonitor(Func<DisplayInfo?> islandDisplay)
    {
        _islandDisplay = islandDisplay;
        _proc = OnEvent;
        _foregroundHook = Native.SetWinEventHook(
            Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND, 0, _proc, 0, 0, 0);
    }

    /// <summary>Checks now, for changes that raise no window event, such as choosing another monitor.</summary>
    public void Refresh()
    {
        nint window = Native.GetForegroundWindow();
        FollowMoves(window);

        var display = _islandDisplay();
        bool fullscreen = window != 0 && display is not null
            && FullscreenRule.IsFullscreen(Snapshot(window), display);
        if (fullscreen == IsFullscreen)
            return;

        IsFullscreen = fullscreen;
        FullscreenChanged?.Invoke(fullscreen);
    }

    /// <summary>
    /// A window can go fullscreen without the foreground changing (F11). Move events are frequent,
    /// so only the foreground program's are subscribed.
    /// </summary>
    private void FollowMoves(nint window)
    {
        Native.GetWindowThreadProcessId(window, out uint process);
        if (process == _movingProcess)
            return;

        if (_moveHook != 0)
            Native.UnhookWinEvent(_moveHook);
        _movingProcess = process;
        _moveHook = process == 0 || process == Environment.ProcessId ? 0 : Native.SetWinEventHook(
            Native.EVENT_OBJECT_LOCATIONCHANGE, Native.EVENT_OBJECT_LOCATIONCHANGE, 0, _proc, process, 0, 0);
    }

    private void OnEvent(nint hook, uint type, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        // Location changes are also raised for carets and child controls; only the window itself matters.
        if (type == Native.EVENT_SYSTEM_FOREGROUND || (idObject == 0 && hwnd == Native.GetForegroundWindow()))
            Refresh();
        if (type == Native.EVENT_SYSTEM_FOREGROUND)
            ForegroundChanged?.Invoke(); // after Refresh, which may have hidden the island
    }

    private static WindowSnapshot Snapshot(nint window)
    {
        Native.GetWindowRect(window, out var r);
        Native.GetWindowThreadProcessId(window, out uint process);
        bool cloaked = Native.DwmGetWindowAttribute(window, Native.DWMWA_CLOAKED, out int value, sizeof(int)) == 0
            && value != 0;
        long style = Native.GetWindowLongPtr(window, Native.GWL_STYLE);

        var name = new char[64];
        string type = new(name, 0, Native.GetClassName(window, name, name.Length));
        // Desktop (also after Win+D), taskbar, task view, and the Start/Search surfaces.
        bool shell = window == Native.GetShellWindow() || type is "Progman" or "WorkerW" or "Shell_TrayWnd"
            or "XamlExplorerHostIslandWindow" or "Windows.UI.Core.CoreWindow";

        return new WindowSnapshot(
            new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top),
            Native.IsWindowVisible(window), cloaked, shell, process == Environment.ProcessId,
            Native.IsZoomed(window) && (style & Native.WS_CAPTION) == Native.WS_CAPTION);
    }

    public void Dispose()
    {
        Native.UnhookWinEvent(_foregroundHook);
        if (_moveHook != 0)
            Native.UnhookWinEvent(_moveHook);
    }
}
